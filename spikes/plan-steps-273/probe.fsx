// Runs only on branch claude/plan-steps-273-ec0901 (parked): it calls code that is not in v2.
// #273: three ways to get an earlier step that the Interpreter folded into one action, on seen lines only (the tuning set
// interpreter-folds.json, both chained-lines sets, and the main set).
//   tail    the odds, in the Interpreter's own reply, that a second action follows the first (no extra call)
//   gate    one closed question about the player's line, two wordings, each in two option orders
//   again   the Interpreter asked again for exactly two actions that roll (every line with one rolling action)
//   schema  the Interpreter's schema with an optional earlier step inside each action
// NEEDS THE GPU: ask first. Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/plan-steps-273/probe.fsx <out.jsonl> [--only N]
#load "../refs.fsx"

open System
open System.Diagnostics
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type EarlierStep = { Intent: string; Kind: ActionKind }

/// The action with the step before it, asked for before the action itself.
type SteppedAction =
    { Actor: CharacterId
      EarlierStep: EarlierStep option
      Intent: string
      Kind: ActionKind }

type SteppedInterpretation = { Actions: SteppedAction list }

let steppedLine =
    "\nEarlierStep: null for almost every action. Only when the player's plan has the character first do another thing that could itself fail, and this action builds on it, write that first thing there with its own kind."

let gateRule =
    "You help run a D&D 5e storybook game. The code rolls the dice. You say how many dice rolls the player's line needs. Most lines need one, even when they tell in several words how the thing is done."

let gateOptions =
    [ "ONE", "one roll decides it all; any other act in the line is easy, safe, or only how the thing is done"
      "TWO",
      "two rolls, one after the other: first a hard or risky act that could fail on its own, then another act that builds on it" ]

let builtRule =
    "You help run a D&D 5e storybook game. The code rolls dice for acts that could fail. You check whether an act of the player's plan was left out."

let builtOptions =
    [ "YES", "an earlier act in the line could fail on its own, and the listed act builds on it, or the other way round"
      "NO", "every other act in the line is easy, safe, or only how the listed act is done" ]

let lines (options: (string * string) list) =
    options |> List.map (fun (word, means) -> $"{word}: {means}") |> String.concat "\n"

let oneWord (options: (string * string) list) = options |> List.map fst |> String.concat " or "

let gateQuestion (input: string) (_: string) options =
    $"The player writes: {input}\nHow many rolls does this need?\n{lines options}\nAnswer with one word: {oneWord options}."

let builtQuestion (input: string) (act: string) options =
    $"The player writes: {input}\nThe act that gets a roll: {act}\nDoes another act in the line need a roll of its own?\n{lines options}\nAnswer with one word: {oneWord options}."

let args = fsi.CommandLineArgs |> Array.toList |> List.skip 1
let out = args.Head
let limit =
    match args with
    | [ _; "--only"; count ] -> int count
    | _ -> Int32.MaxValue

let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults
let ct = CancellationToken.None
(ModelGuard.detect "before the probe").Result |> ignore

let hidden = [ "NoRoll"; "TakeRest"; "Impossible" ] |> List.map (fun name -> typeof<ActionKind>, name)

let timed (work: unit -> 'a) =
    let clock = Stopwatch.StartNew()
    let value = work ()
    value, clock.Elapsed.TotalSeconds

/// The odds that the reply goes on to a second action: the token that closes the first action, or the one after it, where
/// "," competes with "]".
let tail (reply: Llm.JsonReply) =
    let closes (token: string) = token.Contains '}' && (token.Contains ',' || token.Contains ']')
    let texts = reply.Tokens |> List.map fst
    // Every position where a list could end: keep the top odds there, for reading by hand too.
    reply.Tokens
    |> List.indexed
    |> List.filter (fun (_, (token, tops)) ->
        closes token || (tops.Keys |> Seq.exists (fun key -> key.StartsWith ']' || key.Contains "}]")))
    |> List.map (fun (index, (token, tops)) ->
        {| At = index
           Of = texts.Length
           Token = token
           Tops = tops |> Map.toList |> List.filter (fun (_, odds) -> odds > 1e-6) |})

let sets = [ "interpreter-folds"; "interpreter-chains"; "interpreter-chains-blind"; "interpreter" ]

for set in sets do
    for item in Labelled.load $"evals/labelled/{set}.json" |> List.truncate limit do
        let world = Fixtures.world item.Fixture
        let view = Interpret.view world (Fixtures.pages item.Fixture)
        let schema, prompt = Interpret.interpretRequest world view item.Input

        let (reply, _), interpreterSeconds =
            timed (fun () ->
                (Llm.jsonWithLogprobs http Llm.defaults Prompts.interpreter prompt "Interpretation" schema 1000 ct).Result)

        match reply |> Result.bind (fun found -> Json.deserialize<Interpretation> found.Text |> Result.map (fun read -> found, read)) with
        | Error error -> printfn "ERROR %s: %s" item.Input error
        | Ok(found, read) ->
            let one =
                match read.Actions with
                | [ { Kind = Check _ | Contest _ | Attack _ } as only ] -> Some only
                | _ -> None

            let ask agent rule question options (action: PlannedAction) =
                let words = options |> List.map fst
                let act = $"{Slice.name world action.Actor}: {action.Intent}"

                [ options; List.rev options ]
                |> List.map (fun order ->
                    let (odds, _), seconds =
                        timed (fun () -> (Shared.askOdds engine agent rule (question item.Input act order) words ct).Result)

                    {| Odds = odds; Seconds = seconds |})

            let gate = one |> Option.map (ask "gate" gateRule gateQuestion gateOptions)
            let built = one |> Option.map (ask "built" builtRule builtQuestion builtOptions)

            let again =
                one
                // Off the chained lines, only where some wording leans to two: the rest would keep their one action anyway.
                |> Option.filter (fun _ ->
                    let leans word answers =
                        answers
                        |> Option.exists (
                            List.exists (fun (answer: {| Odds: Map<string, float> option; Seconds: float |}) ->
                                answer.Odds |> Option.exists (fun odds -> odds[word] > 0.3))
                        )

                    item.Label.StartsWith "chain" || leans "TWO" gate || leans "YES" built)
                |> Option.map (fun _ ->
                    let offered = Spellcasting.offeredCasters world item.Input world.Party
                    let ids = (Schema.Ids.ofSeen view.Seen).offering world offered

                    let two =
                        Schema.forTypeHiding<Interpretation> hidden ids |> Schema.exactTopList "Actions" 2

                    let (result, _, _), seconds =
                        timed (fun () -> (Llm.runJson<Interpretation> engine.Interpreter "Interpretation" two prompt ct).Result)

                    match result with
                    | Ok read ->
                        let first, second = read.Actions[0], read.Actions[1]
                        let odds, answer, _ = (SideQuestions.askLink engine world item.Input first second ct).Result

                        {| Actions = read.Actions
                           Seconds = seconds
                           Link = answer
                           LinkOdds = odds |}
                    | Error error -> failwith error)

            let stepped, steppedSeconds =
                timed (fun () ->
                    let ids =
                        (Schema.Ids.ofSeen view.Seen)
                            .offering world (Spellcasting.offeredCasters world item.Input world.Party)

                    let agent =
                        Llm.agent (Llm.chatClient http Llm.defaults) "stepped" (Prompts.interpreter + steppedLine) 0.2f

                    let result, _, _ =
                        (Llm.runJson<SteppedInterpretation>
                            agent
                            "Interpretation"
                            (Schema.forType<SteppedInterpretation> ids)
                            prompt
                            ct)
                            .Result

                    result)

            Jsonl.append
                out
                {| Set = set
                   Item = item
                   Actions = read.Actions
                   Seconds = interpreterSeconds
                   Tail = tail found
                   Gate = gate
                   Built = built
                   Again = again
                   Stepped = Result.toOption stepped
                   SteppedSeconds = steppedSeconds |}

            printfn "%s | %s" item.Label item.Input
