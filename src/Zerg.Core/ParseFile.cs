using System.Buffers;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Zerg.Core;

/// <summary>Why a file could not be imported.</summary>
public enum ImportError
{
    /// <summary>Not an exported parse at all.</summary>
    NotAParse,
    /// <summary>One of the addon's own event files, opened by mistake.</summary>
    EventFile,
    /// <summary>Written by a newer Zerg, in a shape this one does not know.</summary>
    TooNew,
    /// <summary>Written by a Zerg from before version 2's millisecond times.</summary>
    TooOld,
    /// <summary>No complete, paused session, so no clock to measure it on.</summary>
    NoSession,
    /// <summary>No event list, or no heal list.</summary>
    NoEvents,
    /// <summary>Larger than any parse Zerg would write.</summary>
    TooLarge,
}

/// <summary>
/// An import that failed. Whatever the reason, the player is told the one
/// thing (<see cref="Invalid"/>): the file is not a parse this Zerg reads,
/// and the likeliest cause is an addon, or a Zerg, of another version. The
/// reason itself is for the log.
/// </summary>
public sealed class ParseImportException(ImportError reason) : Exception(Invalid)
{
    public const string Invalid = "Unable to load parse: invalid format, check VibeXI version.";

    public ImportError Reason { get; } = reason;
}

/// <summary>A parse read back from a file.</summary>
/// <param name="Source">An ordinary reader, so nothing downstream can tell an
/// import from a live file.</param>
/// <param name="Session">The parse's clock, always paused.</param>
/// <param name="Skipped">Event records that did not read as damage rows.</param>
/// <param name="File">The event file the parse was read from, if recorded.</param>
/// <param name="Exported">When it was exported (ISO 8601), if recorded.</param>
public sealed record ImportedParse(EventReader Source, Session Session, int Skipped, string? File, string? Exported);

/// <summary>What a parse's head says of it, read without its records
/// (<see cref="ParseFile.Head(string)"/>): what a list of parses shows.</summary>
/// <param name="Owner">Whose parse: the character the addon ran as, if recorded.</param>
/// <param name="StartedAt">When its clock started, Unix milliseconds.</param>
/// <param name="PausedAt">When its clock stopped.</param>
/// <param name="Length">How long the clock ran, its pauses left out.</param>
/// <param name="Party">How many players it has.</param>
public sealed record ParseHead(string? Owner, double StartedAt, double PausedAt, double Length, int Party);

/// <summary>
/// A paused parse, saved for another copy of Zerg to open.
///
/// <para>The file is the addon's own records plus the two things a reader
/// cannot recover from them: the session clock, and the roster (jobs are
/// written once, on change, so most of them come before the Start press and
/// are not in the event list). Events, heals and job lines are
/// stored in the wire format (Unix milliseconds, <c>mainLvl</c>) and read back through
/// <see cref="EventReader.Feed(EventRecord)"/>, the same path a live line
/// takes, so an import is not a second source that could disagree with the
/// first; it is the first source, replayed.</para>
///
/// <para>Never saved as <c>.jsonl</c>: Zerg follows the newest <c>*.jsonl</c> in
/// the events folder, and an export saved there must not be mistaken for
/// the addon's live file.</para>
/// </summary>
public static class ParseFile
{
    public const string FormatName = "vibexi-parse";
    /// <summary>Bump when the document's shape changes; an older Zerg then
    /// refuses the file with a message rather than misreading it. 2: the
    /// records' <c>t</c> is milliseconds, as the addon's from 2.0.0 is; a
    /// file of 1 had seconds, and is refused (there is no reading both).</summary>
    public const int Version = 2;

    /// <summary>What an export is saved as. A file is told by what is in it,
    /// not by its name.</summary>
    public const string Extension = ".zerg";

    /// <summary>
    /// The largest file Zerg will open as a parse, in bytes. An evening of
    /// alliance combat is a few tens of megabytes; a file past this is not
    /// one Zerg wrote, and reading it would take the window with it.
    /// </summary>
    public const long MaxSize = 200L * 1024 * 1024;

    static readonly JsonDocumentOptions ReadOptions = new() { MaxDepth = 16 };

    // Names as they are, "<b>" and "é" included, not as \u escapes, so a
    // person reading the file reads the names.
    static readonly JsonWriterOptions HeadOptions = new()
    {
        Indented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
    static readonly JsonWriterOptions RowOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// The name an export is offered under: whose parse, and when the pull
    /// began, in local time: "Player_parse_2026.07.30_2130.zerg".
    /// </summary>
    public static string SuggestedName(string? owner, double startedAt)
    {
        var who = new string((owner ?? "").Where(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-').ToArray());
        var when = Format.TryLocal(startedAt, out var d)
            ? "_" + d.ToString("yyyy'.'MM'.'dd'_'HHmm", CultureInfo.InvariantCulture) : "";
        return (who.Length > 0 ? who + "_" : "") + "parse" + when + Extension;
    }

    /// <summary>
    /// Whether an export may be saved under this name. Never as
    /// <c>.jsonl</c>: Zerg follows the newest file of that type in the
    /// events folder, and a parse saved there would be taken for the live
    /// event file.
    /// </summary>
    public static bool CanSaveAs(string path) => !path.TrimEnd().EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase);

    // ------------------------------------------------------------- writing

    /// <summary>
    /// A reader and its session → the text of an export. <paramref name="keep"/>
    /// picks which rows and heals go in, by their wall-clock time (default: all);
    /// <paramref name="file"/> is the event file they came from, for the record;
    /// <paramref name="now"/> is the export time in Unix milliseconds.
    ///
    /// <para>The head is indented for reading; events and heals are one per
    /// line, the way the addon's own file has them, so a long parse stays
    /// something a person can scroll and a diff can line up. The text is
    /// made here and then, so a poll landing while a save dialog is open
    /// cannot change what gets written.</para>
    /// </summary>
    /// <param name="keepDeath">Which death lines go in (default: by their
    /// time, as rows are). A kill is counted with its killing blow, so it can
    /// be in the parse with its line after the end.</param>
    public static string Export(EventReader reader, Session session, Func<double, bool>? keep = null,
                                string? file = null, double? now = null, Func<DeathEvent, bool>? keepDeath = null)
    {
        keep ??= _ => true;
        var keepLine = keepDeath ?? (d => keep(d.T));
        var roster = reader.Roster;
        // Where the clock is read is where the file says it was paused: a
        // snapped session (Session.Snap) is written as one paused there, in
        // the shape every reader already knows. A pause after that point is
        // inside the one the file ends on, and is not written.
        var paused = session.EndedAt ?? session.PausedAt;

        var buffer = new ArrayBufferWriter<byte>(64 * 1024);
        using (var w = new Utf8JsonWriter(buffer, HeadOptions))
        {
            w.WriteStartObject();
            w.WriteString("format", FormatName);
            w.WriteNumber("version", Version);
            w.WriteString("exported", IsoTime(now ?? Session.Now()));
            if (string.IsNullOrEmpty(file)) w.WriteNull("file");
            else w.WriteString("file", file);
            if (roster.Owner is null) w.WriteNull("owner");
            else w.WriteString("owner", roster.Owner);

            w.WriteStartObject("session");
            Number(w, "armedAt", session.ArmedAt);
            Number(w, "startedAt", session.StartedAt);
            w.WriteStartArray("spans");
            foreach (var s in session.Spans)
            {
                if (paused is double end && s.From >= end) continue;
                w.WriteStartObject();
                Number(w, "from", s.From);
                Number(w, "to", s.To);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            Number(w, "pausedAt", paused);
            w.WriteEndObject();

            w.WriteStartObject("kinds");
            foreach (var (name, kind) in roster.Kinds) w.WriteString(name, kind);
            w.WriteEndObject();

            w.WriteStartArray("jobs");
            // The line held at the zero and those written up to the end,
            // with their times: an import reads the job at its own zero,
            // and a range cut from it later at the range's.
            foreach (var (name, lines) in roster.Jobs)
                foreach (var line in Roster.Spanning(lines, session.StartedAt, paused))
                    WriteJob(w, name, line);
            w.WriteEndArray();
            // The object is left open: the two lists follow, a record a line.
            w.Flush();
        }

        var sb = new StringBuilder(Encoding.UTF8.GetString(buffer.WrittenSpan), buffer.WrittenCount + 1024);
        // Support rows are damage rows on the wire, and go back among them
        // in the order they were read, with the enfeeble and death lines as
        // the addon wrote them: a reader files each apart again.
        var events = reader.Events.Concat(reader.Support).Where(e => keep(e.T))
                           .Select(e => (Line: e.Line, Row: e, Enfeeble: false, Death: (DeathEvent?)null))
                           .Concat(reader.Enfeebles.Where(e => keep(e.T))
                                         .Select(e => (Line: e.Line, Row: e, Enfeeble: true, Death: (DeathEvent?)null)))
                           .Concat(reader.Deaths.Where(keepLine)
                                         .Select(d => (Line: d.Line, Row: (CombatEvent)null!, Enfeeble: false, Death: (DeathEvent?)d)))
                           .OrderBy(x => x.Line);
        List(sb, "events", events, (w, x) =>
        {
            if (x.Death is { } d) WriteDeath(w, d);
            else if (x.Enfeeble) WriteEnfeeble(w, x.Row);
            else WriteRow(w, x.Row);
        });
        List(sb, "heals", reader.Heals.Where(h => keep(h.T)), WriteHeal);
        sb.Append("\n}\n");
        return sb.ToString();
    }

    /// <summary>
    /// What <see cref="Import"/> makes of <see cref="Export"/>'s text, made
    /// in memory: the same rows, heals, death lines, kinds, jobs and session,
    /// with nothing written or read. The rows are the reader's own (a row
    /// never changes once read) in lists of the copy's, so the copy can be
    /// measured on another thread while the reader goes on being fed. Null
    /// where an import would refuse the text: no complete session.
    ///
    /// <para>For a run measured again and again (Compare's live side, each
    /// second), where text made and read back each time would cost more the
    /// longer the session ran. The rows keep their line numbers, which are
    /// the addon file's order, as an import's are (<see cref="Import"/>).</para>
    /// </summary>
    public static ImportedParse? Copy(EventReader reader, Session session, Func<double, bool> keep,
                                      string? file = null, double? now = null)
    {
        // The session as Export writes it and ReadSession takes it back.
        var paused = session.EndedAt ?? session.PausedAt;
        if (session.ArmedAt is not double armed || session.StartedAt is not double started
            || paused is not double end || armed > started || end < started) return null;
        var spans = session.Spans.Where(s => s.From < end).OrderBy(s => s.From).ToList();
        double last = started;
        foreach (var span in spans)
        {
            if (span.From < last || span.To > end || span.To < span.From) return null;
            last = span.To;
        }

        var roster = reader.Roster;
        var r = new EventReader(roster.Owner);
        foreach (var (name, kind) in roster.Kinds) r.Roster.Note(name, kind);
        foreach (var (name, lines) in roster.Jobs)
            foreach (var line in Roster.Spanning(lines, started, end))
            {
                // As a job line is read (EventReader): proof the name is one of ours.
                r.Roster.Note(name, "player");
                r.Roster.NoteJob(name, line.Job, line.T);
            }
        r.Events.AddRange(reader.Events.Where(e => keep(e.T)));
        r.Support.AddRange(reader.Support.Where(e => keep(e.T)));
        r.Enfeebles.AddRange(reader.Enfeebles.Where(e => keep(e.T)));
        r.Deaths.AddRange(reader.Deaths.Where(d => keep(d.T)));
        r.Heals.AddRange(reader.Heals.Where(h => keep(h.T)));
        r.Roster.At = started;
        var copied = new Session { ArmedAt = armed, StartedAt = started, Spans = spans, PausedAt = end };
        return new ImportedParse(r, copied, 0, string.IsNullOrEmpty(file) ? null : file, IsoTime(now ?? Session.Now()));
    }

    static void List<T>(StringBuilder sb, string name, IEnumerable<T> rows, Action<Utf8JsonWriter, T> write)
    {
        sb.Append(",\n  \"").Append(name).Append("\": [");
        var line = new ArrayBufferWriter<byte>(512);
        using var w = new Utf8JsonWriter(line, RowOptions);
        bool first = true;
        foreach (var row in rows)
        {
            line.ResetWrittenCount();
            w.Reset(line);
            write(w, row);
            w.Flush();
            sb.Append(first ? "\n    " : ",\n    ").Append(Encoding.UTF8.GetString(line.WrittenSpan));
            first = false;
        }
        if (!first) sb.Append("\n  ");
        sb.Append(']');
    }

    /// <summary>A number, or null for none. Nothing Zerg holds is not
    /// finite (<see cref="EventRecord"/> refuses it), and JSON has no
    /// spelling for one if it were.</summary>
    static void Number(Utf8JsonWriter w, string name, double? v)
    {
        if (v is double d && double.IsFinite(d)) w.WriteNumber(name, d);
        else w.WriteNull(name);
    }

    /// <summary>A row → the record the addon wrote. The inverse of reading it.</summary>
    static void WriteRow(Utf8JsonWriter w, CombatEvent e)
    {
        w.WriteStartObject();
        Number(w, "t", e.T);
        Number(w, "seq", e.Seq);
        Number(w, "use", e.Use);
        w.WriteString("kind", e.Kind);
        w.WriteString("actor", e.Actor);
        w.WriteString("actorKind", e.ActorKind);
        w.WriteString("action", e.Action);
        Number(w, "actionId", e.ActionId);
        w.WriteString("target", e.Target);
        w.WriteString("targetKind", e.TargetKind);
        if (e.TargetId is double id) w.WriteNumber("targetId", id);
        Number(w, "dmg", e.Dmg);
        w.WriteBoolean("hit", e.Hit);
        w.WriteBoolean("crit", e.Crit);
        w.WriteBoolean("burst", e.Burst);
        Number(w, "msg", e.Msg);
        // As the addon writes them: only a pet's own rows carry these.
        if (!string.IsNullOrEmpty(e.Owner)) w.WriteString("owner", e.Owner);
        if (!string.IsNullOrEmpty(e.Pet)) w.WriteString("pet", e.Pet);
        w.WriteEndObject();
    }

    /// <summary>An enfeeble → the enfeeble line the addon wrote: its kind is
    /// the line's <c>via</c> (<see cref="EventReader.Enfeebles"/>).</summary>
    static void WriteEnfeeble(Utf8JsonWriter w, CombatEvent e)
    {
        w.WriteStartObject();
        w.WriteString("kind", "enfeeble");
        Number(w, "t", e.T);
        Number(w, "seq", e.Seq);
        Number(w, "use", e.Use);
        w.WriteString("via", e.Kind);
        w.WriteString("actor", e.Actor);
        w.WriteString("actorKind", e.ActorKind);
        w.WriteString("action", e.Action);
        Number(w, "actionId", e.ActionId);
        w.WriteString("target", e.Target);
        w.WriteString("targetKind", e.TargetKind);
        if (e.TargetId is double id) w.WriteNumber("targetId", id);
        w.WriteBoolean("hit", e.Hit);
        Number(w, "msg", e.Msg);
        if (!string.IsNullOrEmpty(e.Owner)) w.WriteString("owner", e.Owner);
        if (!string.IsNullOrEmpty(e.Pet)) w.WriteString("pet", e.Pet);
        w.WriteEndObject();
    }

    /// <summary>A death → the death line the addon wrote: a monster's names
    /// its killer and its id, a player's neither.</summary>
    static void WriteDeath(Utf8JsonWriter w, DeathEvent d)
    {
        w.WriteStartObject();
        w.WriteString("kind", "death");
        Number(w, "t", d.T);
        Number(w, "seq", d.Seq);
        if (d.Actor.Length > 0)
        {
            w.WriteString("actor", d.Actor);
            w.WriteString("actorKind", d.ActorKind);
        }
        w.WriteString("target", d.Target);
        w.WriteString("targetKind", d.TargetKind);
        if (d.TargetId is double id) w.WriteNumber("targetId", id);
        Number(w, "msg", d.Msg);
        if (!string.IsNullOrEmpty(d.Owner)) w.WriteString("owner", d.Owner);
        if (!string.IsNullOrEmpty(d.Pet)) w.WriteString("pet", d.Pet);
        w.WriteEndObject();
    }

    /// <summary>A heal → the heal line the addon wrote.</summary>
    static void WriteHeal(Utf8JsonWriter w, HealEvent h)
    {
        w.WriteStartObject();
        w.WriteString("kind", "heal");
        Number(w, "t", h.T);
        Number(w, "seq", h.Seq);
        Number(w, "use", h.Use);
        w.WriteString("via", h.Via);
        w.WriteString("actor", h.Actor);
        w.WriteString("actorKind", h.ActorKind);
        w.WriteString("action", h.Action);
        Number(w, "actionId", h.ActionId);
        w.WriteString("target", h.Target);
        w.WriteString("targetKind", h.TargetKind);
        Number(w, "hp", h.Hp);
        Number(w, "msg", h.Msg);
        if (!string.IsNullOrEmpty(h.Owner)) w.WriteString("owner", h.Owner);
        if (!string.IsNullOrEmpty(h.Pet)) w.WriteString("pet", h.Pet);
        w.WriteEndObject();
    }

    /// <summary>A roster job → the job line it came from; the sub-job trio is
    /// left out when there is no sub-job, as the addon writes it, and the
    /// time when the line had none (a parse exported before times were kept).</summary>
    static void WriteJob(Utf8JsonWriter w, string name, JobLine line)
    {
        var j = line.Job;
        w.WriteStartObject();
        w.WriteString("kind", "job");
        if (line.T is double t) Number(w, "t", t);
        w.WriteString("actor", name);
        w.WriteString("main", j.Main);
        Number(w, "mainId", j.MainId);
        Number(w, "mainLvl", j.MainLevel);
        if (j.HasSub)
        {
            w.WriteString("sub", j.Sub);
            Number(w, "subId", j.SubId);
            Number(w, "subLvl", j.SubLevel);
        }
        w.WriteEndObject();
    }

    /// <summary>Unix milliseconds → "2026-10-02T21:07:45.123Z".</summary>
    static string IsoTime(double ms)
    {
        ms = Math.Clamp(Math.Truncate(ms), 0, DateTimeOffset.MaxValue.ToUnixTimeMilliseconds());
        return DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime
                             .ToString("yyyy'-'MM'-'dd'T'HH':'mm':'ss'.'fff'Z'", CultureInfo.InvariantCulture);
    }

    // ------------------------------------------------------------- reading

    /// <summary>
    /// A session read back from a file: shape-checked, and required to be
    /// paused. Export is only offered while paused, so an unpaused session is not
    /// one Zerg wrote, and it would be meaningless if it were: its clock would
    /// count on from the moment of import over a file with nothing new in it.
    ///
    /// <para>Every time is one a clock can show, and the pauses are whole,
    /// apart and inside the session: <see cref="Session.PausedBefore"/> reads
    /// them that way, and a file whose pauses overlap or lie outside the
    /// session is not one Zerg wrote.</para>
    /// </summary>
    static Session? ReadSession(JsonElement s)
    {
        if (s.ValueKind != JsonValueKind.Object) return null;
        if (Time(s, "armedAt") is not double armed || Time(s, "startedAt") is not double started
            || Time(s, "pausedAt") is not double paused || armed > started || paused < started) return null;
        if (!s.TryGetProperty("spans", out var list) || list.ValueKind != JsonValueKind.Array) return null;
        var spans = new List<PauseSpan>();
        foreach (var item in list.EnumerateArray())
        {
            if (Time(item, "from") is not double from || Time(item, "to") is not double to || to < from)
                return null;
            spans.Add(new PauseSpan(from, to));
        }
        spans.Sort((a, b) => a.From.CompareTo(b.From));
        double last = started;
        foreach (var span in spans)
        {
            if (span.From < last || span.To > paused) return null;
            last = span.To;
        }
        return new Session
        {
            ArmedAt = armed,
            StartedAt = started,
            Spans = spans,
            PausedAt = paused,
        };
    }

    /// <summary>A time a clock can show, in Unix milliseconds, or null.</summary>
    static double? Time(JsonElement o, string name) =>
        o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d)
        && d >= 0 && d <= EventRecord.LatestTime ? d : null;

    /// <summary>Where a record stands in the addon's file: its time, then its
    /// seq among the lines of that time. One without either stands first, and
    /// is refused as it is read.</summary>
    static (double T, double Seq) OrderOf(JsonElement e) =>
        (NumberOf(e, "t") ?? double.NegativeInfinity, NumberOf(e, "seq") ?? double.NegativeInfinity);

    static double? NumberOf(JsonElement o, string name) =>
        o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : null;

    /// <summary>A record of the addon's: an object with a kind.</summary>
    static bool IsRecord(JsonElement e) => KindOf(e).Length > 0;

    /// <summary>The first line is a record on its own: an addon event file.</summary>
    static bool LooksLikeEventFile(string text)
    {
        var nl = text.IndexOf('\n');
        return EventRecord.Parse(nl < 0 ? text : text[..nl]) is { Kind.Length: > 0 };
    }

    static string? Text(JsonElement o, string name) =>
        o.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s
            ? s : null;

    static string KindOf(JsonElement e) =>
        e.ValueKind == JsonValueKind.Object ? Text(e, "kind") ?? "" : "";

    /// <summary>The refusal for a file too large to be a parse, before it is read.</summary>
    public static ParseImportException TooLarge() => new(ImportError.TooLarge);

    /// <summary>
    /// Text → the parse it holds, or a <see cref="ParseImportException"/>
    /// saying why not. Detection is by content, whatever the file is called.
    /// </summary>
    public static ImportedParse Import(string text)
    {
        JsonDocument parsed;
        try
        {
            parsed = JsonDocument.Parse(text, ReadOptions);
        }
        catch (Exception e) when (e is JsonException or ArgumentException)
        {
            throw LooksLikeEventFile(text)
                ? new ParseImportException(ImportError.EventFile)
                : new ParseImportException(ImportError.NotAParse);
        }
        using var _ = parsed;
        var doc = parsed.RootElement;

        if (doc.ValueKind != JsonValueKind.Object || Text(doc, "format") != FormatName)
            throw IsRecord(doc)
                ? new ParseImportException(ImportError.EventFile)
                : new ParseImportException(ImportError.NotAParse);
        if (!doc.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number)
            throw new ParseImportException(ImportError.NotAParse);
        if (version.GetDouble() > Version)
            throw new ParseImportException(ImportError.TooNew);
        if (version.GetDouble() < Version)
            throw new ParseImportException(ImportError.TooOld);
        var session = (doc.TryGetProperty("session", out var s) ? ReadSession(s) : null)
            ?? throw new ParseImportException(ImportError.NoSession);
        if (!doc.TryGetProperty("events", out var events) || events.ValueKind != JsonValueKind.Array)
            throw new ParseImportException(ImportError.NoEvents);
        if (!doc.TryGetProperty("heals", out var heals) || heals.ValueKind != JsonValueKind.Array)
            throw new ParseImportException(ImportError.NoEvents);

        if (!doc.TryGetProperty("kinds", out var kinds) || kinds.ValueKind != JsonValueKind.Object
            || !doc.TryGetProperty("jobs", out var jobs) || jobs.ValueKind != JsonValueKind.Array)
            throw new ParseImportException(ImportError.NotAParse);

        var r = new EventReader(Text(doc, "owner"));
        // Classifications first, so the events' own kinds meet the same
        // first-answer-wins rule they met when they were live.
        foreach (var k in kinds.EnumerateObject())
            if (k.Value.ValueKind == JsonValueKind.String) r.Roster.Note(k.Name, k.Value.GetString());
        foreach (var j in jobs.EnumerateArray())
            if (KindOf(j) == "job") r.Feed(EventRecord.Read(j));

        // The heals are a list of their own in the file, and go back among
        // the events where the addon wrote them, by time and then seq: a
        // line number is compared across the lists (a death's next action,
        // Kills), so it must keep the addon file's order, not the export's.
        var healList = heals.EnumerateArray().Where(h => KindOf(h) == "heal").ToList();
        int next = 0;
        int skipped = 0;
        foreach (var ev in events.EnumerateArray())
        {
            var at = OrderOf(ev);
            while (next < healList.Count && OrderOf(healList[next]).CompareTo(at) < 0)
                r.Feed(EventRecord.Read(healList[next++]));
            // A job record here would be filed, not counted; nothing Export
            // writes puts one in this list, so it is refused, not obeyed. A
            // support row, an enfeeble or a death is no damage row and is
            // filed, not skipped.
            int filed = r.Support.Count + r.Enfeebles.Count + r.Deaths.Count;
            if (KindOf(ev) == "job"
                || (r.Feed(EventRecord.Read(ev)) == null && r.Support.Count + r.Enfeebles.Count + r.Deaths.Count == filed))
                skipped++;
        }
        while (next < healList.Count) r.Feed(EventRecord.Read(healList[next++]));

        r.Roster.At = session.StartedAt;
        return new ImportedParse(r, session, skipped, Text(doc, "file"), Text(doc, "exported"));
    }

    // ---------------------------------------------------------------- head

    /// <summary>How far into a file its head is looked for. Export writes
    /// the head first, a few kilobytes of it (an alliance's evening, a
    /// dozen); past this, the file is not one Zerg wrote.</summary>
    public const int HeadReach = 64 * 1024;

    /// <summary>
    /// What a parse file's head says of it, from its first
    /// <see cref="HeadReach"/> bytes alone: for a list of parses, which reads
    /// a line's facts without reading a parse that may run to megabytes.
    /// Null for anything that is not a parse this Zerg opens (another
    /// version's, an event file, a file cut short in its head), and for a
    /// file that cannot be read. The records are not looked at: a parse
    /// listed may still be refused when it is opened.
    /// </summary>
    public static ParseHead? Head(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read,
                                          FileShare.ReadWrite | FileShare.Delete, bufferSize: 1);
            return Head(fs);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>A parse's head, read from the start of <paramref name="stream"/>.</summary>
    public static ParseHead? Head(Stream stream)
    {
        var buffer = new byte[HeadReach];
        int read = stream.ReadAtLeast(buffer, HeadReach, throwOnEndOfStream: false);
        return Head(buffer.AsSpan(0, read), final: read < HeadReach);
    }

    /// <summary>The head's properties, one by one up to the event list,
    /// which Export writes after them. A document that ends before it, or a
    /// value cut off at the end of the bytes read, is no head.</summary>
    static ParseHead? Head(ReadOnlySpan<byte> bytes, bool final)
    {
        // A byte order mark, which Export does not write but an editor may.
        if (bytes.StartsWith("﻿"u8)) bytes = bytes[3..];
        var reader = new Utf8JsonReader(bytes, final, new JsonReaderState(new JsonReaderOptions { MaxDepth = 16 }));
        string? format = null, owner = null;
        double? version = null;
        Session? session = null;
        int party = 0;
        try
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return null;
            while (true)
            {
                if (!reader.Read() || reader.TokenType != JsonTokenType.PropertyName) return null;
                var name = reader.GetString();
                if (name == "events") break;
                if (!JsonDocument.TryParseValue(ref reader, out var value)) return null;
                using var _ = value;
                var v = value.RootElement;
                switch (name)
                {
                    case "format": format = v.ValueKind == JsonValueKind.String ? v.GetString() : null; break;
                    case "version": version = v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null; break;
                    case "owner": owner = v.ValueKind == JsonValueKind.String ? v.GetString() : null; break;
                    case "session": session = ReadSession(v); break;
                    case "kinds":
                        if (v.ValueKind == JsonValueKind.Object)
                            party = v.EnumerateObject().Count(k => k.Value.ValueKind == JsonValueKind.String
                                                                   && k.Value.GetString() == "player");
                        break;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }
        if (format != FormatName || version != Version || session is not { StartedAt: double started, PausedAt: double paused })
            return null;
        return new ParseHead(string.IsNullOrEmpty(owner) ? null : owner, started, paused, session.Elapsed(paused), party);
    }
}
