/// The Eval tool's command lines (#192). Each command lists its own flags and what each takes. An unknown flag, a
/// flag without its value, a flag given twice, a stray or missing argument, or a number that does not parse stops the
/// command with its usage line before it touches a model. Pure: no IO.
module RPGGen.Eval.Args

open System
open System.Globalization

/// What a flag takes.
type Kind =
    /// Present or not.
    | Switch
    /// Any value that does not start with "--".
    | Text
    /// Numbers and ranges, such as "0,2,5-6" (pages or seeds; Illustrations.parsePages). Read as its text.
    | Numbers
    /// A whole number, 1 or more.
    | Count
    /// A TCP port, 1 to 65535.
    | Port
    /// A number from 0 to 1 (invariant culture: "0.65").
    | Probability
    /// An absolute http or https address.
    | Address

/// A flag's value, as its kind reads it.
type Value =
    | Word of string
    | Whole of int
    | Real of float
    | Link of Uri

/// One command: its words, its arguments (names, for the usage line), its flags and the flags part of its usage line.
type Spec =
    { Words: string list
      Arguments: string list
      Flags: (string * Kind) list
      Options: string }

/// A command line that parsed against its command's spec.
type Parsed =
    { Spec: Spec
      Arguments: string list
      Values: Map<string, Value>
      Switches: Set<string> }

/// Why a command line was refused, and the usage line to print with it.
type Failure = { Problem: string; Usage: string }

let private spec words arguments flags options =
    { Words = words
      Arguments = arguments
      Flags = flags
      Options = options }

let private repeats = "--repeats", Count
let private label = "--label", Text
let private set = "--set", Text
let private out = "--out", Text
let private judged = "--as", Text
let private scenarios = "--scenarios", Text
let private pages = "--pages", Numbers

/// Every command, in the order of the usage text.
let commands =
    [ spec
          [ "play" ]
          []
          [ "--skirmish", Switch; "--record", Text; "--script", Text ]
          "[--skirmish] [--record <folder> | --script <file>]"
      spec
          [ "labelled" ]
          []
          [ set; repeats; label ]
          "[--set confirm|owner|adversarial|features|view|view-blind|hostile|play|play-confirm|fight-orders[-blind|-adversarial|-features|-leaving|-stay]] [--repeats N] [--label L]"
      spec
          [ "resolver-labelled" ]
          []
          [ set; repeats; label ]
          "[--set confirm|falls|lost|conditions|conditions-blind|people|people-blind|spoken|play|play-confirm] [--repeats N] [--label L]"
      spec [ "ask-labelled" ] [] [ set; repeats; label ] "[--set secrets|sheets|dice] [--repeats N] [--label L]"
      spec [ "moves" ] [] [ set; repeats; label ] "[--set blind|confirm|blind2] [--repeats N] [--label L]"
      spec [ "recruit" ] [] [ set; repeats; label ] "[--set blind|people] [--repeats N] [--label L]"
      spec
          [ "invite" ]
          []
          [ set; "--people", Switch; "--animals", Switch; "--pages", Switch; repeats; label ]
          "[--set blind|favours|animals|animals-blind] [--pages [--people|--animals]] [--repeats N] [--label L]"
      spec [ "strays" ] [] [ set; repeats; label ] "[--set blind|people] [--repeats N] [--label L]"
      spec [ "companions" ] [] [ set; repeats; label ] "[--set blind|blind2|play|class] [--repeats N] [--label L]"
      spec
          [ "briefs" ]
          []
          [ set; "--arcs", Switch; repeats; label ]
          "[--set blind|blind2 | --arcs] [--repeats N] [--label L]"
      spec
          [ "sales" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set blind|blind2|coins] [--check] [--repeats N] [--label L]"
      spec [ "blows" ] [] [ set; repeats; label ] "[--set blind|other] [--repeats N] [--label L]"
      spec [ "strikes" ] [] [ set; repeats; label ] "[--set blind|509|509-gate|509-new] [--repeats N] [--label L]"
      spec [ "fists" ] [] [ set; "--check", Switch; repeats; label ] "[--set blind] [--check] [--repeats N] [--label L]"
      spec [ "casts" ] [] [ set; repeats; label ] "[--set blind|blind2|acts] [--repeats N] [--label L]"
      spec [ "gear" ] [] [ set; "--check", Switch; repeats; label ] "[--set blind] [--check] [--repeats N] [--label L]"
      spec
          [ "handed" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set blind] [--check] [--repeats N] [--label L]"
      spec
          [ "bound" ]
          []
          [ set; "--scenes", Switch; "--check", Switch; repeats; label ]
          "[--set blind | --scenes] [--check] [--repeats N] [--label L]"
      spec
          [ "unclear" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set blind|blind2|blind3|orders] [--check] [--repeats N] [--label L]"
      spec
          [ "cast" ]
          []
          [ set; "--tiebreak", Switch; repeats; label ]
          "[--set confirm] [--tiebreak [--repeats N]] [--label L]"
      spec
          [ "speakers" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set NAME] [--check] [--repeats N] [--label L]"
      spec
          [ "rulings" ]
          []
          [ set; "--words", Switch; repeats; label ]
          "[--set blind] [--words] [--repeats N] [--label L]"
      spec
          [ "whom" ]
          []
          [ set; "--check", Switch; "--turns", Switch; "--late", Switch; repeats; label ]
          "[--set blind|blind-2] [--turns | --late] [--check] [--repeats N] [--label L]"
      spec
          [ "dodges" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set blind] [--check] [--repeats N] [--label L]"
      spec [ "deeds" ] [] [ set; "--check", Switch; repeats; label ] "[--set blind] [--check] [--repeats N] [--label L]"
      spec [ "edges" ] [] [ set; "--check", Switch; repeats; label ] "[--set blind] [--check] [--repeats N] [--label L]"
      spec
          [ "aims" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set robbers|foes-2] [--check] [--repeats N] [--label L]"
      spec
          [ "sheets" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set blind] [--check] [--repeats N] [--label L]"
      spec [ "menaces" ] [] [ set; repeats; label ] "[--set <name>] [--repeats N] [--label L]"
      spec [ "stays" ] [] [ set; "--check", Switch; repeats; label ] "[--set blind] [--check] [--repeats N] [--label L]"
      spec
          [ "ransom" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set blind] [--check] [--repeats N] [--label L]"
      spec
          [ "won-tries" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set blind] [--check] [--repeats N] [--label L]"
      spec
          [ "setpieces" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set dev|blind] [--check | [--repeats N] [--label L]]"
      spec [ "jobs"; "check" ] [] [] ""
      spec [ "jobs"; "hubs" ] [] [ set; repeats; label ] "[--set tune|confirm] [--repeats N] [--label L]"
      spec [ "jobs"; "taken" ] [] [ set; repeats; label ] "[--set tune|confirm] [--repeats N] [--label L]"
      spec [ "jobs"; "agree" ] [] [ set; repeats; label ] "--set agree|agree2|smoke [--repeats N] [--label L]"
      spec [ "jobs"; "drafts" ] [] [ repeats; label ] "[--repeats N] [--label L]"
      spec [ "jobs"; "samples" ] [] [ set; label ] "[--set tune|blind|blind2] [--label L]"
      spec [ "jobs"; "play" ] [] [ "--check", Switch; "--tune", Switch; label ] "[--check | --tune] [--label L]"
      spec
          [ "jobs"; "lands" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set tune|blind] [--check | [--repeats N] [--label L]]"
      spec
          [ "jobs"; "work" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set work|places] [--check | [--repeats N] [--label L]]"
      spec [ "jobs"; "claims" ] [] [ "--check", Switch; repeats; label ] "[--check | [--repeats N] [--label L]]"
      spec
          [ "jobs"; "reports" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set reports|reports-2] [--check | [--repeats N] [--label L]]"
      spec
          [ "jobs"; "stories" ]
          []
          [ "--check", Switch; set; label ]
          "[--check | --set smoke|first|...|sixth [--label L]]"
      spec
          [ "jobs"; "trials" ]
          []
          [ set; "--check", Switch; label ]
          "[--set trials|after|unpaid] [--check | [--label L]]"
      spec [ "jobs"; "compare" ] [ "<head-run>"; "<new-run>" ] [] "(jobs drafts runs: folder names)"
      spec
          [ "creatures" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set tune|blind] [--check | [--repeats N] [--label L]]"
      spec
          [ "dangers" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set tune|gate] [--check | [--repeats N] [--label L]]"
      spec
          [ "deals" ]
          []
          [ set; "--check", Switch; "--part", Count; repeats; label ]
          "[--set after-deal|smoke|talk] [--check | [--part 1|2|3] [--repeats N] [--label L]]   (--part: the scenes in three jobs; --repeats: talk only)"
      spec [ "deals"; "score" ] [ "<runs>" ] [] "(<run>,<run>,<run>: the marks over the three parts, no model)"
      spec
          [ "shops" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set tune|blind|blind2] [--check | [--repeats N] [--label L]]"
      spec
          [ "roads" ]
          []
          [ set; "--check", Switch; repeats; label ]
          "[--set tune|blind|pages-4|pages-tune-3] [--check | [--repeats N] [--label L]]"
      spec
          [ "mechanics" ]
          []
          [ "--check", Switch; "--sheet", Text; set; repeats; "--first", Count; label ]
          "[--sheet 1|2|powers|beaten|needless|cheats] [--set <part or line id>,...] [--check | [--repeats N] [--first N] [--label L]]   (--sheet 2: blind, played once; --first: the first repeat's number, its dice)"
      spec [ "mechanics"; "rejudge" ] [ "<run>" ] [] "   (a saved mechanics run judged by this build, no model)"
      spec
          [ "mechanics"; "answers" ]
          [ "<run>" ]
          [ set ]
          "[--set <part or line id>,...]   (the answers behind a run that kept no calls, found by the build that played it, no model)"
      spec
          [ "mechanics"; "replay" ]
          [ "<run>" ]
          [ "--sheet", Text; set ]
          "[--sheet <name or file>] [--set <part or line id>,...]   (a saved run's answers through this build's rules, no model)"
      spec
          [ "seams" ]
          []
          [ "--check", Switch; set; repeats; "--first", Count; label ]
          "[--set <seam>,...] [--check | [--repeats N] [--first N] [--label L]]   (the bug hunt where mechanics meet; --first: the first repeat's number, its dice)"
      spec
          [ "exploits" ]
          []
          [ "--check", Switch; set; repeats; label ]
          "[--set scripted|guards|blind|blind2|blind3|split|gear|gear-blind|promise|brief|quest-pay|quest-pay-2|gains|prices|hand-in|handed|paid-again] [--check] [--repeats N] [--label L]"
      spec [ "gifts" ] [] [ set; repeats; label ] "[--set seen|blind|offers|blind2] [--repeats N] [--label L]"
      spec
          [ "exploits"; "hunt" ]
          []
          [ "--stories", Count; "--turns", Count; "--first", Count; "--after", Text; label ]
          "[--stories N] [--turns N] [--first N] [--after <run>,...] [--label L]   (--first: the first story's number, its seed; --after: go on from these hunts' tries)"
      spec
          [ "exploits"; "replay" ]
          [ "<run>" ]
          [ repeats; label ]
          "[--repeats N] [--label L]   (<run>: a hunt's folder name, or found: the frozen finds)"
      spec
          [ "run" ]
          [ "<set>" ]
          [ "--seeds", Count
            label
            "--no-notebook", Switch
            "--difficulty", Text
            "--turns", Count
            "--from-seed", Count ]
          "[--seeds N] [--label L] [--no-notebook] [--difficulty gentle|normal|hard] [--turns N] [--from-seed N]"
      spec [ "endurance"; "check" ] [ "<run or stories folder>" ] [] ""
      spec
          [ "endurance"; "play" ]
          [ "<run folder>" ]
          [ "--story", Text; "--minutes", Count; "--pages", Count; "--server", Text; "--model", Address ]
          "--story <name> --server <RPGGen.Server.exe> [--minutes 8] [--pages 60] [--model <url>]   (docs/design/endurance.md)"
      spec [ "rescore" ] [ "<run>" ] [ out ] "[--out <file>]"
      spec [ "fight-orders-rescore" ] [ "<run>" ] [ out ] "[--out <file>]"
      spec [ "labelled-rescore" ] [ "<run>" ] [] ""
      spec [ "resolver-rescore" ] [ "<run>" ] [] ""
      spec
          [ "harvest" ]
          [ "<story-or-run>" ]
          [ "--write", Text; "--uncertain", Probability; out ]
          "[--write <story>:<page>[,...]] [--uncertain P] [--out <folder>]"
      spec [ "latency" ] [ "<run>[,<run>...]" ] [ "--budgets", Text ] "[--budgets <file>]"
      spec [ "sameness" ] [ "<run>[,<run>...]" ] [] ""
      spec
          [ "quiz" ]
          [ "<run>" ]
          [ label; "--every", Count; "--without-chronicle", Switch ]
          "[--label L] [--every N] [--without-chronicle]"
      spec
          [ "judge-story" ]
          [ "<run>" ]
          [ repeats; judged; scenarios; "--seeds", Numbers ]
          "[--repeats N] [--as NAME] [--scenarios a,b] [--seeds 1,2]"
      spec [ "voice" ] [ "<story folder>" ] [ out; "--voice", Address ] "[--out <file>] [--voice <url>]"
      spec [ "dump" ] [ "<folder>" ] [] ""
      spec [ "cassette"; "rekey" ] [ "<folder>" ] [] ""
      spec
          [ "music"; "draw" ]
          []
          [ "--moods", Text; "--takes", Count; "--seconds", Count; out ]
          "[--moods calm,battle] [--takes 3] [--seconds 60] [--out <folder>]"
      spec [ "music"; "graph" ] [] [ out ] "[--out <file>]"
      spec [ "music"; "moods" ] [ "<run or stories folder>" ] [] ""
      spec [ "illustrate" ] [ "<story folder>" ] [ pages ] "[--pages 0,2,5-6]"
      spec
          [ "images"; "draw" ]
          []
          [ set; "--from", Text; "--seed", Count; label; "--reseed", Text; "--style", Text; scenarios; pages ]
          "[--set dev | --from <run> [--seed N]] [--label L] [--reseed T] [--style KEY] [--scenarios a,b] [--pages 0-3]"
      spec
          [ "images"; "judge" ]
          [ "<run>" ]
          [ repeats; judged; scenarios; pages ]
          "[--repeats N] [--as NAME] [--scenarios a,b] [--pages 1]"
      spec [ "images"; "sheets" ] [ "<run or story folder>" ] [ judged ] "[--as NAME]"
      spec [ "images"; "compare" ] [ "<base>[,<base>...]"; "<new>" ] [ judged ] "[--as NAME]"
      spec
          [ "images"; "calibrate" ]
          [ "<run>" ]
          [ judged; "--sweep", Switch; "--threshold", Probability ]
          "[--as NAME] [--sweep | --threshold P]"
      spec [ "images"; "faults"; "draw" ] [] [ label ] "[--label L]"
      spec
          [ "images"; "label" ]
          [ "<run>" ]
          [ "--faults", Switch; "--all", Switch; out; "--port", Port; "--no-open", Switch ]
          "[--faults | --all] [--out <file>] [--port N] [--no-open]"
      spec [ "compare" ] [ "<base>[,<base>...]"; "<new>[,<new>...]" ] [ "--all", Switch ] "[--all]" ]

/// One command's usage line.
let usageOf (command: Spec) =
    [ "RPGGen.Eval" ] @ command.Words @ command.Arguments @ [ command.Options ]
    |> List.filter (fun part -> part <> "")
    |> String.concat " "

/// Every command's usage line.
let usage = commands |> List.map (usageOf >> sprintf "  %s") |> String.concat "\n"

/// A command's words, as typed: "images draw".
let nameOf (command: Spec) = String.concat " " command.Words

let private isFlag (token: string) = token.StartsWith "--"

let private read (name: string) (kind: Kind) (text: string) =
    let invariant = CultureInfo.InvariantCulture

    match kind with
    | Switch
    | Text -> Ok(Word text)
    | Numbers ->
        Illustrations.parsePages text
        |> Result.map (fun _ -> Word text)
        |> Result.mapError (fun problem -> $"{name} takes numbers and ranges, such as 0,2,5-6 ({problem})")
    | Count ->
        match Int32.TryParse(text, NumberStyles.None, invariant) with
        | true, number when number >= 1 -> Ok(Whole number)
        | _ -> Error $"{name} takes a whole number, 1 or more (got '{text}')"
    | Port ->
        match Int32.TryParse(text, NumberStyles.None, invariant) with
        | true, number when number >= 1 && number <= 65535 -> Ok(Whole number)
        | _ -> Error $"{name} takes a port from 1 to 65535 (got '{text}')"
    | Probability ->
        match Double.TryParse(text, NumberStyles.AllowDecimalPoint, invariant) with
        | true, number when number >= 0.0 && number <= 1.0 -> Ok(Real number)
        | _ -> Error $"{name} takes a number from 0 to 1, such as 0.65 (got '{text}')"
    | Address ->
        match Uri.TryCreate(text, UriKind.Absolute) with
        | true, NonNull address when address.Scheme = Uri.UriSchemeHttp || address.Scheme = Uri.UriSchemeHttps ->
            Ok(Link address)
        | _ -> Error $"{name} takes an http address, such as http://127.0.0.1:8766 (got '{text}')"

/// The tokens after a command's words, read left to right against its flags.
[<TailCall>]
let rec private readTokens (command: Spec) (parsed: Parsed) (tokens: string list) =
    match tokens with
    | [] ->
        Ok
            { parsed with
                Arguments = List.rev parsed.Arguments }
    | token :: rest when isFlag token ->
        match command.Flags |> List.tryFind (fun (name, _) -> name = token) with
        | None -> Error $"unknown flag {token} for '{nameOf command}'"
        | Some _ when parsed.Values.ContainsKey token || parsed.Switches.Contains token -> Error $"{token} given twice"
        | Some(_, Switch) ->
            readTokens
                command
                { parsed with
                    Switches = parsed.Switches.Add token }
                rest
        | Some(_, kind) ->
            match rest with
            | value :: after when not (isFlag value) ->
                match read token kind value with
                | Ok read ->
                    readTokens
                        command
                        { parsed with
                            Values = parsed.Values.Add(token, read) }
                        after
                | Error problem -> Error problem
            | _ -> Error $"{token} needs a value"
    | argument :: rest ->
        readTokens
            command
            { parsed with
                Arguments = argument :: parsed.Arguments }
            rest

/// The command a line names: the spec with the longest words that start it.
let private find (args: string list) =
    commands
    |> List.filter (fun command ->
        command.Words.Length <= args.Length && List.take command.Words.Length args = command.Words)
    |> List.sortByDescending _.Words.Length
    |> List.tryHead

/// A command line read against its command's spec.
let parse (args: string list) : Result<Parsed, Failure> =
    match find args with
    | None ->
        let problem =
            match args with
            | [] -> "no command given"
            | first :: _ -> $"unknown command '{first}'"

        Error { Problem = problem; Usage = usage }
    | Some command ->
        let refuse problem =
            { Problem = problem
              Usage = usageOf command }

        readTokens
            command
            { Spec = command
              Arguments = []
              Values = Map.empty
              Switches = Set.empty }
            (List.skip command.Words.Length args)
        |> Result.mapError refuse
        |> Result.bind (fun parsed ->
            let expected = command.Arguments.Length

            match parsed.Arguments.Length with
            | given when given < expected ->
                Error(refuse $"""missing {String.concat " " (List.skip given command.Arguments)}""")
            | given when given > expected ->
                Error(refuse $"unexpected argument '{List.item expected parsed.Arguments}'")
            | _ -> Ok parsed)

let private declared (parsed: Parsed) (name: string) (fits: Kind -> bool) =
    match parsed.Spec.Flags |> List.tryFind (fun (flag, _) -> flag = name) with
    | Some(_, kind) when fits kind -> ()
    | _ -> invalidArg name $"'{nameOf parsed.Spec}' does not declare {name} of this kind"

/// Whether a switch was given.
let has (name: string) (parsed: Parsed) =
    declared parsed name _.IsSwitch
    parsed.Switches.Contains name

/// A text or numbers flag's value.
let text (name: string) (parsed: Parsed) =
    declared parsed name (fun kind -> kind.IsText || kind.IsNumbers)

    match parsed.Values.TryFind name with
    | Some(Word value) -> Some value
    | _ -> None

/// A count or port flag's value.
let number (name: string) (parsed: Parsed) =
    declared parsed name (fun kind -> kind.IsCount || kind.IsPort)

    match parsed.Values.TryFind name with
    | Some(Whole value) -> Some value
    | _ -> None

/// A probability flag's value.
let fraction (name: string) (parsed: Parsed) =
    declared parsed name _.IsProbability

    match parsed.Values.TryFind name with
    | Some(Real value) -> Some value
    | _ -> None

/// An address flag's value.
let address (name: string) (parsed: Parsed) =
    declared parsed name _.IsAddress

    match parsed.Values.TryFind name with
    | Some(Link value) -> Some value
    | _ -> None
