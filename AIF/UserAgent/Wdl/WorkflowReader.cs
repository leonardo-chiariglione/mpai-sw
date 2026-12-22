using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Mpai.Wdl;

// READS A WORKFLOW DESCRIPTION. Line-oriented, and deliberately strict: a line it
// does not recognise is an error naming the line number, not a line skipped. A
// workflow obtained from a Service and run by an interpreter must fail where it is
// wrong, not where the consequence shows.
//
// A continuation is a line that does not begin with a step keyword, which is what
// lets a long "take" carry its text over several lines as the reference workflows
// do. Indentation is for the reader, not for the reader of this file.
public sealed class WorkflowReader
{
    public sealed class WorkflowSyntaxError : Exception
    {
        public WorkflowSyntaxError(int line, string what)
            : base("line " + line + ": " + what) { }
    }

    private static readonly Regex Header =
        new(@"^workflow\s+(?<name>\S+)\s+over\s+(?<modules>\S+)\s*$", RegexOptions.Compiled);

    private static readonly Regex Ask =
        new(@"^ask\s+Controller\s+to\s+(?<verb>start|stop|pause|resume)\b\s*(?<rest>.*)$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // M3213 3.5: what the User Agent asks of the Controller about its Module's AIMs.
    private static readonly Regex AskStatus =
        new(@"^ask\s+Controller\s+for\s+status\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // Where the Module's Shared Storage is held is the User's decision, made through
    // the User Agent: 'ask Controller to keep storage in "<where>"', the words
    // taking {Label} of what the User gave.
    private static readonly Regex AskStorage =
        new(@"^ask\s+Controller\s+to\s+keep\s+storage\s+in\s+(?<where>.+?)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // A STEP OF THE TRUST PROTOCOL, not a datum: 'ask Controller to join "<service>" [as "<name>"] [role <Role>]'. The service is one the User decided to trust; the User Agent knows its Trust
    // Authority (the anchor) and where it is reached (the rendezvous), and passes them to the Controller. The workflow names the service and nothing of how to trust it.
    private static readonly Regex AskJoin =
        new(@"^ask\s+Controller\s+to\s+join\s+(?<service>""[^""]*""|\S+)(\s+as\s+(?<as>""[^""]*""|\S+))?(\s+role\s+(?<role>\S+))?\s*$",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    // AIF V3.0 Workflow Description: 'ask Controller to leave' closes those links; 'ask Controller to admit by "<policy>"' makes the Controller the Trust Authority for the External
    // links of the Module, under the policy (the roles it admits, the conditions of admission, which roles exchange). The policy is written between one pair of quotes and may hold quotes.
    private static readonly Regex AskLeave =
        new(@"^ask\s+Controller\s+to\s+leave\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex AskAdmit =
        new(@"^ask\s+Controller\s+to\s+admit\s+by\s+""(?<policy>.*)""\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex AskStopAim =
        new(@"^ask\s+Controller\s+to\s+stop\s+AIM\s+(?<aim>\S+)\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex Datum =
        new(@"^(?<label>[A-Za-z_][\w]*)\s*\(\s*(?<type>[^):]+?)\s*(?::\s*(?<pn>\d+)\s*)?\)\s*(?:=\s*(?<lit>.*))?$",
            RegexOptions.Compiled);

    // THE PROCESS ACTIONS OF MPAI-MMM TECHNOLOGIES, the closed list 'perform' and 'needs' name.
    private const string ProcessActionNames =
        "Authenticate|Author|Convert|Discover|Execute|Hide|Identify|Interpret|License|MM-Add|MM-Animate|MM-Capture|MM-Move|MM-Send|MU-Actuate|MU-Add|MU-Animate|MU-Move|MU-Send|"
        + "Modify|Post|Property Change|Register|Resolve|Rights Change|Transact|UM-Actuate|UM-Capture|UM-Send|Validate";

    private static readonly Regex PerformLine = new(
        @"^\(\s*(?<type>[^):]+?)\s*(?::\s*(?<pn>\d+)\s*)?\)\s+(?<pa>" + ProcessActionNames + @")(?<complements>(\s+(Nil|To|From|At|With)\s+""[^""]*"")*)(\s+for\s+(?<s>\d+)s)?$",
        RegexOptions.Compiled);

    private static readonly Regex ComplementPart = new(@"(?<kind>Nil|To|From|At|With)\s+""(?<value>[^""]*)""", RegexOptions.Compiled);

    private static readonly Regex NeedPart = new(@"^(?<pa>" + ProcessActionNames + @")(\s+""(?<item>[^""]+)"")?$", RegexOptions.Compiled);

    public Workflow Read(string text)
    {
        var lines = Normalise(text);
        if (lines.Count == 0) throw new WorkflowSyntaxError(0, "the workflow is empty.");

        var m = Header.Match(lines[0].Text.Trim());
        if (!m.Success)
            throw new WorkflowSyntaxError(lines[0].Line,
                "a workflow begins 'workflow <name> over <Module>'.");

        var name    = m.Groups["name"].Value;
        var modules = m.Groups["modules"].Value.Split(',')
                       .Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        if (modules.Count != 1)
            throw new WorkflowSyntaxError(lines[0].Line, "a workflow is over one Module: the workflow drives that Module and no other. Write 'workflow <name> over <Module>'.");

        var onStart    = new List<Step>();
        var onStop     = new List<Step>();
        var onDegraded = new List<Step>();
        List<Step>? current = null;

        var needs = new List<Need>();

        int i = 1;
        while (i < lines.Count)
        {
            var line = lines[i].Text.Trim();

            // 'needs <Process Action> ["<Item>"], ...' - the Rights the steps require; written before the first 'on'.
            if (line.StartsWith("needs ", StringComparison.Ordinal))
            {
                if (current is not null) throw new WorkflowSyntaxError(lines[i].Line, "'needs' is written before 'on Start:'.");
                foreach (var one in SplitData(line.Substring("needs ".Length)))
                {
                    var need = NeedPart.Match(one);
                    if (!need.Success) throw new WorkflowSyntaxError(lines[i].Line, "'" + one + "' is not '<Process Action> [\"<Item>\"]'.");
                    needs.Add(new Need(need.Groups["pa"].Value, need.Groups["item"].Success ? need.Groups["item"].Value : null));
                }
                i++;
                continue;
            }

            if (line.Equals("on Start:", StringComparison.OrdinalIgnoreCase)) { current = onStart; i++; continue; }
            if (line.Equals("on Stop:",  StringComparison.OrdinalIgnoreCase)) { current = onStop;  i++; continue; }
            if (line.Equals("on Degraded:", StringComparison.OrdinalIgnoreCase)) { current = onDegraded; i++; continue; }

            if (current is null)
                throw new WorkflowSyntaxError(lines[i].Line, "a step outside 'on Start:', 'on Stop:' or 'on Degraded:'.");

            current.Add(ReadOne(lines, ref i));
        }

        // A STEP OUTSIDE THE NEEDS IS REFUSED, naming its line: what the Workflow says it requires is what it asks for.
        foreach (var step in All(onStart).Concat(All(onStop)).Concat(All(onDegraded)).Where(s => s.Kind == StepKind.Perform))
            if (!needs.Any(n => n.ProcessAction == step.ProcessAction && (n.Item is null || step.Complements.Any(c => c.Value == n.Item))))
                throw new WorkflowSyntaxError(step.Line, "'perform " + step.ProcessAction + "' is not in the 'needs' of the Workflow.");

        return new Workflow { Name = name, Modules = modules, OnStart = onStart, OnStop = onStop, OnDegraded = onDegraded, Needs = needs };
    }

    private static IEnumerable<Step> All(IEnumerable<Step> steps) =>
        steps.SelectMany(s => new[] { s }.Concat(All(s.Body)).Concat(All(s.Else)));

    // READS ONE STEP, AND WHERE IT IS A BLOCK, WHAT IS INSIDE IT. A block owns
    // every following line indented further than itself:
    //
    //     loop until Stop:                branch on Identification {
    //         acquire ...                     present ...
    //         ask Controller to ...       } else {
    //                                         display ...
    //                                     }
    //
    // Indentation is the structure in the first form and braces in the second,
    // which is the notation the four reference workflows already use. A block
    // that ends because the indent fell back is closed without ceremony.
    private Step ReadOne(List<SourceLine> lines, ref int i)
    {
        var here = lines[i];
        var line = here.Text.Trim();

        if (line.StartsWith("loop ", StringComparison.OrdinalIgnoreCase))
        {
            if (!line.TrimEnd().EndsWith(":", StringComparison.Ordinal))
                throw new WorkflowSyntaxError(here.Line, "'loop until Stop:' expects a ':'.");
            i++;
            var body = ReadBlock(lines, ref i, here.Indent);
            return new Step { Kind = StepKind.Loop, Body = body, Line = here.Line };
        }

        if (line.StartsWith("branch ", StringComparison.OrdinalIgnoreCase))
        {
            // branch on <name> {                     - tests a Boolean
            // branch on <name> contains "<text>" {   - tests what was said
            //
            // A Boolean means one thing and is the better test. But a person asked a
            // question answers in words, and an App that asks must be able to read
            // the answer.
            var m = Regex.Match(line,
                @"^branch\s+on\s+(?<v>[A-Za-z_][\w]*)" +
                @"(\s+contains\s+""(?<c>[^""]*)"")?\s*\{?\s*$",
                RegexOptions.IgnoreCase);
            if (!m.Success)
                throw new WorkflowSyntaxError(here.Line,
                    "'branch' expects 'branch on <name> {' or 'branch on <name> contains \"<text>\" {'.");
            i++;
            var body = ReadBraced(lines, ref i, out var hasElse);
            var alt  = hasElse ? ReadBraced(lines, ref i, out _) : new List<Step>();
            return new Step { Kind = StepKind.Branch, Variable = m.Groups["v"].Value,
                              Contains = m.Groups["c"].Success ? m.Groups["c"].Value : null,
                              Body = body, Else = alt, Line = here.Line };
        }

        i++;

        // MEANWHILE (N-78): a prefix of a rendering - prompt, display, present - that the next step does not wait for.
        if (line.StartsWith("meanwhile ", StringComparison.OrdinalIgnoreCase))
        {
            var inner = ReadStep(here.Line, line.Substring("meanwhile ".Length).Trim());
            if (inner.Kind is not (StepKind.Prompt or StepKind.Display or StepKind.Present))
                throw new WorkflowSyntaxError(here.Line, "'meanwhile' is written before 'prompt', 'display' or 'present' only.");
            return new Step { Kind = inner.Kind, Text = inner.Text, Labels = inner.Labels, Line = here.Line, Meanwhile = true };
        }

        // TWO THINGS BEGIN WITH 'ask'. 'ask Controller to ...' is a request of the
        // Controller and is read as such; anything else beginning 'ask' is the User
        // Agent asking for data by Data Type and Port Number.
        if (line.StartsWith("ask ", StringComparison.OrdinalIgnoreCase) &&
            !Regex.IsMatch(line, @"^ask\s+Controller\b", RegexOptions.IgnoreCase))
            return ReadStep(here.Line, "askfor " + line.Substring(4).Trim());

        return ReadStep(here.Line, line);
    }

    // Everything indented further than the line that opened the block.
    private List<Step> ReadBlock(List<SourceLine> lines, ref int i, int openedAt)
    {
        var body = new List<Step>();
        while (i < lines.Count && lines[i].Indent > openedAt)
        {
            var t = lines[i].Text.Trim();
            if (t.Equals("on Start:", StringComparison.OrdinalIgnoreCase) ||
                t.Equals("on Stop:",  StringComparison.OrdinalIgnoreCase) ||
                t.Equals("on Degraded:", StringComparison.OrdinalIgnoreCase)) break;
            body.Add(ReadOne(lines, ref i));
        }
        return body;
    }

    // Everything up to the closing brace. '} else {' both closes and reopens.
    private List<Step> ReadBraced(List<SourceLine> lines, ref int i, out bool hasElse)
    {
        var body = new List<Step>();
        hasElse = false;

        while (i < lines.Count)
        {
            var t = lines[i].Text.Trim();

            if (Regex.IsMatch(t, @"^\}\s*else\s*\{?$", RegexOptions.IgnoreCase))
            { hasElse = true; i++; return body; }

            if (t == "}") { i++; return body; }

            body.Add(ReadOne(lines, ref i));
        }
        throw new WorkflowSyntaxError(lines.Count > 0 ? lines[lines.Count - 1].Line : 0,
                                      "a 'branch' was opened and never closed.");
    }

    private Step ReadStep(int n, string line)
    {
        if (AskStatus.IsMatch(line))
            return new Step { Kind = StepKind.Status, Line = n };

        var storage = AskStorage.Match(line);
        if (storage.Success)
            return new Step { Kind = StepKind.KeepStorage, Text = storage.Groups["where"].Value.Trim().Trim('"'), Line = n };

        var join = AskJoin.Match(line);
        if (join.Success)
            return new Step
            {
                Kind = StepKind.JoinService, Text = join.Groups["service"].Value.Trim('"'),
                Name = join.Groups["as"].Success ? join.Groups["as"].Value.Trim('"') : null,
                Role = join.Groups["role"].Success ? join.Groups["role"].Value : null, Line = n
            };

        if (AskLeave.IsMatch(line))
            return new Step { Kind = StepKind.LeaveService, Line = n };

        var admit = AskAdmit.Match(line);
        if (admit.Success)
            return new Step { Kind = StepKind.AdmitService, Text = admit.Groups["policy"].Value, Line = n };

        var stopAim = AskStopAim.Match(line);
        if (stopAim.Success)
            return new Step { Kind = StepKind.StopAim, Variable = stopAim.Groups["aim"].Value, Line = n };

        var ask = Ask.Match(line);
        if (ask.Success)
            return ReadRequest(n, ask.Groups["verb"].Value.ToLowerInvariant(),
                                  ask.Groups["rest"].Value.Trim());

        var (verb, rest) = Split(line);
        switch (verb.ToLowerInvariant())
        {
            case "acquire":
            {
                // WHICHEVER COMES FIRST. 'or' names alternatives - speech or typed
                // text, say - that the User Agent waits for together; the first to
                // arrive is kept, and a 'branch on <label>' then follows the path
                // it opened:
                //
                //     acquire UserSpeech (OSD-BSO-V1.5) via VAD or UserText (OSD-BTO-V1.5)
                //     branch on UserText { ... } else { ... }
                var parts = SplitAlternatives(rest);
                if (parts.Count > 1)
                {
                    var alternatives = parts.Select(p => ReadAcquire(n, p)).ToList();
                    var first = alternatives[0];
                    return new Step { Kind = StepKind.Acquire, Port = first.Port, ViaVad = first.ViaVad,
                                      Qualifier = first.Qualifier, Alternatives = alternatives, Line = n };
                }
                return ReadAcquire(n, rest);
            }
            case "type":
                return new Step { Kind = StepKind.Type, Port = ReadDatum(n, rest).Port, Line = n };

            // A RECORD PLAYED TO A BOUNDARY PORT (M3219 3.5), for the life of the
            // workflow: the track of the record with that Data Type and Port
            // Number, at the pace it was recorded at, or a multiple of it.
            //
            //     stream Camera (OSD-BVO-V1.5) from record "drive-1" [at x2]
            //
            // OR WHAT A DEVICE PRODUCES (M3237 3.2): each datum of that Data Type the
            // device gives, written to the boundary Port as it comes.
            //
            //     stream Motion (CAV-SPD-V2.0) from device "Vehicle"
            case "stream":
            {
                var d = StreamDeviceLine.Match(rest.Trim());
                if (d.Success)
                    return new Step { Kind = StepKind.Stream, Port = ReadDatum(n, d.Groups["datum"].Value).Port,
                                      Text = d.Groups["device"].Value, FromDevice = true, Line = n };
                var m = StreamLine.Match(rest.Trim());
                if (!m.Success)
                    throw new WorkflowSyntaxError(n, "'stream' expects '<label> (<DataType>[:<PortNumber>]) from record \"<name>\" [at x<rate>]' or '... from device \"<name>\"'.");
                var rate = m.Groups["rate"].Success ? double.Parse(m.Groups["rate"].Value, CultureInfo.InvariantCulture) : 1;
                if (rate <= 0) throw new WorkflowSyntaxError(n, "'stream' plays at a rate above 0.");
                return new Step { Kind = StepKind.Stream, Port = ReadDatum(n, m.Groups["datum"].Value).Port,
                                  Text = m.Groups["record"].Value, Rate = rate, Line = n };
            }

            // WHAT A BOUNDARY PORT GIVES, TO A DEVICE (M3205 3.1.1, M3237 3.2), for the
            // life of the workflow: each datum the Port gives is delivered to it. The
            // User Agent owns the act, and can interlock it.
            //
            //     deliver Brake (CAV-BRC-V2.0) to device "Vehicle"
            case "deliver":
            {
                var m = DeliverLine.Match(rest.Trim());
                if (!m.Success)
                    throw new WorkflowSyntaxError(n, "'deliver' expects '<label> (<DataType>[:<PortNumber>]) to device \"<name>\"'.");
                return new Step { Kind = StepKind.Deliver, Port = ReadDatum(n, m.Groups["datum"].Value).Port,
                                  Text = m.Groups["device"].Value, Line = n };
            }


            // A STEP THAT WAITS FOR THE PERSON. The word is the App's, and the
            // client shows it on a button: an App decides what a person is invited
            // to do, because only the App knows what is about to happen.
            // LEAVE THE ENCLOSING LOOP. A conversation a person has ended should
            // not go round again.
            case "end":
                return new Step { Kind = StepKind.EndLoop, Line = n };

            // A PROCESS ACTION IS ASKED OF THE MODULE (PGM-AUA 4.4): the datum is the Process Action of MPAI-MMM, offered at the Input Port of that Data Type; the step ends with the
            // Response of the M-Instance, which the Module has also received. The step does not act on the M-Instance by itself.
            //
            //     perform (MMM-PAT-V3.0) Property Change Nil "Apt-FrontDoor" With "OpenState=Open"
            case "perform":
            {
                var m = PerformLine.Match(rest.Trim());
                if (!m.Success)
                    throw new WorkflowSyntaxError(n, "'perform' expects '(<DataType>[:<PortNumber>]) <Process Action> [Nil|To|From|At|With \"<value>\"]... [for <n>s]'.");
                return new Step
                {
                    Kind = StepKind.Perform, ProcessAction = m.Groups["pa"].Value, Line = n,
                    Port = new PortRef("", m.Groups["type"].Value.Trim(), m.Groups["pn"].Success ? int.Parse(m.Groups["pn"].Value, CultureInfo.InvariantCulture) : 1),
                    Complements = ComplementPart.Matches(m.Groups["complements"].Value).Select(c => new Complement(c.Groups["kind"].Value, c.Groups["value"].Value)).ToList(),
                    Duration = TimeSpan.FromSeconds(m.Groups["s"].Success ? int.Parse(m.Groups["s"].Value, CultureInfo.InvariantCulture) : 60)
                };
            }

            // WHAT IS SAID TO A PERSON IS A STEP. The words go in at the Port the
            // Module declares for them; the Speech Object and the Face Descriptors
            // come back, and the User Agent renders them through the physical
            // layer it owns - it cannot render what it has not received, which is
            // why both sides are named.
            //
            //     say (OSD-BTO-V1.5:1) "Select a picture."
            //         give (OSD-BSO-V1.5), (PAF-FDO-V1.6)
            //
            // The step ends when she has finished speaking.
            case "say":
            {
                int at = rest.LastIndexOf(" give ", StringComparison.OrdinalIgnoreCase);   // the last: the words may contain " give " ("I will give it to you")
                if (at < 0) throw new WorkflowSyntaxError(n, "'say' expects words then 'give'.");

                var head = rest.Substring(0, at).Trim();
                var tail = rest.Substring(at + 6).Trim();

                var m = Regex.Match(head, @"^\(\s*(?<type>[^):]+?)\s*(?::\s*(?<pn>\d+)\s*)?\)\s*(?<lit>.*)$");
                if (!m.Success) throw new WorkflowSyntaxError(n, "'say' expects a Data Type then the words.");

                var inPort = new PortRef("", m.Groups["type"].Value.Trim(),
                    m.Groups["pn"].Success ? int.Parse(m.Groups["pn"].Value) : 1);

                var outs = SplitData(tail).Select(one =>
                {
                    var g2 = Regex.Match(one.Trim(), @"^\(\s*(?<type>[^):]+?)\s*(?::\s*(?<pn>\d+)\s*)?\)$");
                    if (!g2.Success) throw new WorkflowSyntaxError(n, "'say' expects '(<type>[:n])' after give.");
                    return new PortRef("", g2.Groups["type"].Value.Trim(),
                        g2.Groups["pn"].Success ? int.Parse(g2.Groups["pn"].Value) : 1);
                }).ToList();
                if (outs.Count == 0) throw new WorkflowSyntaxError(n, "'say' names nothing to give back.");

                return new Step { Kind = StepKind.Say, Port = inPort, Ports = outs,
                                  Literal = Unquote(m.Groups["lit"].Value.Trim()), Line = n };
            }

            case "await":
                return new Step { Kind = StepKind.Await, Text = Unquote(rest), Line = n };

            case "prompt":
                return new Step { Kind = StepKind.Prompt, Text = Unquote(rest), Line = n };

            case "display":
                return new Step { Kind = StepKind.Display, Labels = Names(rest), Line = n };

            case "present":
                return new Step { Kind = StepKind.Present, Labels = Names(rest), Line = n };

            case "wait":
                return new Step { Kind = StepKind.Wait, Duration = ReadDuration(n, rest), Line = n };

            case "set":
            {
                var eq = rest.IndexOf('=');
                if (eq < 0) throw new WorkflowSyntaxError(n, "'set' expects '<name> = <value>'.");
                return new Step { Kind = StepKind.Set,
                                  Variable = rest.Substring(0, eq).Trim(),
                                  Value = Unquote(rest.Substring(eq + 1).Trim()), Line = n };
            }
            // OFFER AND ASK. The User Agent offers the Controller data identified
            // by Data Type and Port Number, and asks for data identified the same
            // way. One Module under a Controller, so nothing names it.
            // A WORKFLOW MAY RUN AN APP. The datum names an Application; the User
            // Agent obtains that Application's Workflow Description, gives it a
            // Controller of its own, interprets it, and returns here when it ends.
            //
            // This is neither a request of the Controller nor an act upon the real
            // world: it directs the User Agent itself, as loop, branch and end do.
            case "run":
                return new Step { Kind = StepKind.Run, Labels = Names(rest), Line = n };

            // OFFER: the datum a label holds, an inline value, or what a device gives.
            //
            //     offer Voice (OSD-BSO-V1.5:1) from device "VoiceIn"
            //
            // The device is the User Agent's own: the Controller is offered the datum at the Port named by Data Type and Port Number, and nothing else.
            case "offer":
            {
                var fd = StreamDeviceLine.Match(rest.Trim());
                if (fd.Success)
                {
                    var dd = ReadDatum(n, fd.Groups["datum"].Value);
                    return new Step { Kind = StepKind.Take, Port = dd.Port, Text = fd.Groups["device"].Value, FromDevice = true, Line = n };
                }
                var od = ReadDatum(n, rest);
                var written = rest.IndexOf('=') is var eq and >= 0 ? rest[(eq + 1)..].TrimStart() : "";
                return new Step { Kind = StepKind.Take, Port = od.Port, Literal = od.Literal, LiteralIsInstance = od.Literal is not null && written.StartsWith('{'), Line = n };
            }

            case "askfor":
            {
                var wanted = SplitData(rest).Select(d => ReadDatum(n, d).Port).ToList();
                if (wanted.Count == 0) throw new WorkflowSyntaxError(n, "'ask' names no datum.");
                return new Step { Kind = StepKind.Give, Ports = wanted, Line = n };
            }

            default:
                throw new WorkflowSyntaxError(n, "'" + verb + "' is not a step of this notation.");
        }
    }
    private Step ReadRequest(int n, string verb, string rest)
    {
        // start, stop, pause and resume take nothing after them: text left on the line is an error, not dropped
        if (rest.Length > 0) throw new WorkflowSyntaxError(n, "'ask Controller to " + verb + "' takes nothing after it, and '" + rest + "' follows.");
        switch (verb)
        {
            // start, stop, pause, resume take no argument: one Controller, one Module.
            case "start":  return new Step { Kind = StepKind.StartModule,  Line = n };
            case "stop":   return new Step { Kind = StepKind.StopModule,   Line = n };
            case "pause":  return new Step { Kind = StepKind.PauseModule,  Line = n };
            case "resume": return new Step { Kind = StepKind.ResumeModule, Line = n };

            default:
                throw new WorkflowSyntaxError(n, "the Controller is not asked to '" + verb + "'.");
        }
    }

    private static readonly Regex StreamDeviceLine = new(
        @"^(?<datum>.+?\))\s+from\s+device\s+""(?<device>[^""]+)""$", RegexOptions.IgnoreCase);

    private static readonly Regex DeliverLine = new(
        @"^(?<datum>.+?\))\s+to\s+device\s+""(?<device>[^""]+)""$", RegexOptions.IgnoreCase);

    private static readonly Regex StreamLine = new(
        @"^(?<datum>.+?\))\s+from\s+record\s+""(?<record>[^""]+)""(\s+at\s+x(?<rate>[0-9]+(\.[0-9]+)?))?$",
        RegexOptions.IgnoreCase);

    private (PortRef Port, string? Literal) ReadDatum(int n, string s)
    {
        var m = Datum.Match(s.Trim());
        if (!m.Success)
            throw new WorkflowSyntaxError(n, "'" + s.Trim() + "' is not '<label> (<DataType>[:<PortNumber>])'.");

        var pn = m.Groups["pn"].Success
            ? int.Parse(m.Groups["pn"].Value, CultureInfo.InvariantCulture) : 1;
        var port = new PortRef(m.Groups["label"].Value, m.Groups["type"].Value.Trim(), pn);
        var lit  = m.Groups["lit"].Success ? Unquote(m.Groups["lit"].Value.Trim()) : null;
        return (port, lit);
    }

    // ---- lines -------------------------------------------------------------

    private readonly record struct SourceLine(int Line, string Text, int Indent);

    // Strips comments and blank lines, and joins a continuation onto the line it continues. A line that does not begin with a step keyword continues
    // the line before only where that line is not finished: a value = { ... } still open, a quoted text still open (a prompt, an offer's text over
    // several lines), or an 'or' that gives an acquisition its next alternative. Anywhere else it is a syntax error (N-92, 2026-12-21; the audit, WDL):
    // a word mistyped at the start of a step was joined to the step above and changed it without a word.
    private static List<SourceLine> Normalise(string text)
    {
        var raw = text.Replace("\r\n", "\n").Split('\n');
        var joined = new List<SourceLine>();

        for (int i = 0; i < raw.Length; i++)
        {
            var s = raw[i];
            int hash = IndexOfComment(s);
            if (hash >= 0) s = s.Substring(0, hash);
            var t = s.Trim();
            if (t.Length == 0) continue;

            int indent = s.Length - s.TrimStart().Length;

            if (joined.Count > 0 && (IsContinuation(t) || OpenValue(joined[joined.Count - 1].Text)))
            {
                var last = joined[joined.Count - 1];
                if (!OpenValue(last.Text) && !OpenQuote(last.Text) && !(t.StartsWith("or ", StringComparison.Ordinal) && last.Text.StartsWith("acquire ", StringComparison.OrdinalIgnoreCase)))
                    throw new WorkflowSyntaxError(i + 1, $"'{(t.Length > 40 ? t[..40] + "..." : t)}' begins no step, and the line before is finished: a line continues the one before only inside an open value or text, or as the 'or' of an acquisition.");
                joined[joined.Count - 1] = new SourceLine(last.Line, last.Text + " " + t, last.Indent);
            }
            else joined.Add(new SourceLine(i + 1, t, indent));
        }
        return joined;
    }

    // A VALUE STILL OPEN: the line gives a datum a value = { ... } whose braces are not yet closed, so the next line, even one that begins with a brace, continues it
    // (an instance written over several lines, as JSON is). Braces inside strings are not counted.
    private static bool OpenValue(string line)
    {
        var at = line.IndexOf("= {", StringComparison.Ordinal);
        if (at < 0) return false;
        int depth = 0; bool quoted = false;
        for (int i = at + 2; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '\\' && quoted) { i++; continue; }
            if (c == '"') quoted = !quoted;
            else if (!quoted && c == '{') depth++;
            else if (!quoted && c == '}') depth--;
        }
        return depth > 0;
    }

    // A QUOTED TEXT STILL OPEN at the end of the line: an odd number of quotes, a quote escaped inside the text not counted.
    private static bool OpenQuote(string line)
    {
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == '\\' && quoted) { i++; continue; }
            if (line[i] == '"') quoted = !quoted;
        }
        return quoted;
    }

    // One acquisition: its datum, whether it waits for the speaker to stop, and
    // the Qualifier of what is wanted.
    private Step ReadAcquire(int n, string rest)
    {
        rest = rest.Trim();
        var viaVad = rest.EndsWith("via VAD", StringComparison.OrdinalIgnoreCase);
        if (viaVad) rest = rest.Substring(0, rest.Length - "via VAD".Length).Trim();

        // THE REQUEST CARRIES A QUALIFIER. A Qualifier describes; it does not
        // choose. The User Agent says what it wants - a format, a capture
        // device, whatever the Qualifier can express - by writing the fields
        // it cares about and leaving the rest absent.
        //
        //     acquire Picture (OSD-BVO-V1.5) = {
        //         "Formats": { "Content": { "2D": { "Static": "JPEG" } } }
        //     }
        //
        // It is the Qualifier's own JSON, carried through untouched, so a
        // field added to the Qualifier tomorrow can be asked for without a
        // change to this notation.
        string? qualifier = null;
        var brace = rest.IndexOf('{');
        if (brace > 0 && rest.LastIndexOf('=', brace) > 0)
        {
            qualifier = rest.Substring(brace).Trim();
            rest      = rest.Substring(0, rest.LastIndexOf('=', brace)).Trim();
        }

        return new Step { Kind = StepKind.Acquire, Port = ReadDatum(n, rest).Port,
                          ViaVad = viaVad, Qualifier = qualifier, Line = n };
    }

    // 'or' separates alternatives, except inside quotes or a Qualifier's braces.
    private static List<string> SplitAlternatives(string rest)
    {
        var parts = new List<string>();
        int depth = 0, start = 0;
        bool quoted = false;
        for (int i = 0; i < rest.Length; i++)
        {
            char c = rest[i];
            if (c == '"') quoted = !quoted;
            else if (!quoted && c == '{') depth++;
            else if (!quoted && c == '}') depth--;
            else if (!quoted && depth == 0 && i + 4 <= rest.Length &&
                     char.IsWhiteSpace(c) &&
                     string.Compare(rest, i + 1, "or", 0, 2, StringComparison.OrdinalIgnoreCase) == 0 &&
                     i + 3 < rest.Length && char.IsWhiteSpace(rest[i + 3]))
            {
                parts.Add(rest.Substring(start, i - start).Trim());
                start = i + 4;
                i += 3;
            }
        }
        parts.Add(rest.Substring(start).Trim());
        return parts;
    }

    private static readonly string[] Starters =
    {
        "workflow ", "on Start:", "on Stop:", "on Degraded:", "ask ", "acquire ", "type ", "prompt ",
        "display ", "present ", "wait ", "set ", "loop ", "branch ", "await ", "end", "say ", "offer ", "ask ", "run ", "run ",
        "stream ", "deliver ", "meanwhile ", "perform ", "needs "
    };

    // A brace stands on its own: it closes a block and is not a continuation
    // of the line above it.
    private static bool IsContinuation(string t) =>
        !t.StartsWith("}", StringComparison.Ordinal) &&
        !Starters.Any(p => t.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    // A '#' inside quotes is text, not a comment.
    private static int IndexOfComment(string s)
    {
        bool inQuote = false;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '"') inQuote = !inQuote;
            else if (s[i] == '#' && !inQuote) return i;
        }
        return -1;
    }

    private static (string Verb, string Tail) Split(string line)
    {
        int sp = line.IndexOf(' ');
        return sp < 0 ? (line, string.Empty)
                      : (line.Substring(0, sp), line.Substring(sp + 1).Trim());
    }

    private static string Unquote(string s) =>
        s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"'
            ? s.Substring(1, s.Length - 2) : s;

    private static List<string> Names(string s) =>
        s.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

    // Splits on commas that are not inside parentheses or quotes.
    private static List<string> SplitData(string s)
    {
        var parts = new List<string>();
        int depth = 0; bool q = false; int start = 0;
        for (int i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '"') q = !q;
            else if (!q && c == '(') depth++;
            else if (!q && c == ')') depth--;
            else if (!q && depth == 0 && c == ',') { parts.Add(s.Substring(start, i - start)); start = i + 1; }
        }
        parts.Add(s.Substring(start));
        return parts.Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
    }

    private static TimeSpan ReadDuration(int n, string s)
    {
        s = s.Trim();
        if (s.EndsWith("ms", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(s.Substring(0, s.Length - 2), NumberStyles.Any,
                            CultureInfo.InvariantCulture, out var ms))
            return TimeSpan.FromMilliseconds(ms);
        if (s.EndsWith("s", StringComparison.OrdinalIgnoreCase) &&
            double.TryParse(s.Substring(0, s.Length - 1), NumberStyles.Any,
                            CultureInfo.InvariantCulture, out var sec))
            return TimeSpan.FromSeconds(sec);
        throw new WorkflowSyntaxError(n, "'" + s + "' is not a duration, such as 1s or 250ms.");
    }
}