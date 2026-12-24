// Runs only on branch claude/plan-steps-273-ec0901 (parked): it calls code that is not in v2.
// #273, second probe, on the one-action answers the first one saved (probe.fsx). It found that the two-tries question
// separates folded plans from ordinary lines when TWO is listed first, and that a second answer of two actions gave the
// second one to the hero standing by. So:
//   gates   four wordings of the two-tries question, TWO first, one call each
//   splits  two ways to ask the Interpreter for the two tries, each read by the link question
// NEEDS THE GPU: ask first. Usage, after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/plan-steps-273/probe2.fsx <probe-1.jsonl> <out.jsonl>
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Set: string
      Item: Labelled.Item
      Actions: PlannedAction list }

/// The two tries by name.
type TwoTries =
    { FirstTry: PlannedAction
      SecondTry: PlannedAction }

/// The same with no actor: code knows whose plan it splits, and fills it in.
type Try = { Intent: string; Kind: ActionKind }
type OwnTries = { FirstTry: Try; SecondTry: Try }

let args = fsi.CommandLineArgs |> Array.toList |> List.skip 1
let source, out = args[0], args[1]
let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults
let ct = CancellationToken.None
(ModelGuard.detect "before the probe").Result |> ignore

let rule =
    "You help run a D&D 5e storybook game. The code rolls the dice. You say how many dice rolls the player's line needs. Most lines need one, even when they tell in several words how the thing is done."

let examples =
    "\nBram spits on his hands and climbs the rope: ONE.\nBram climbs the rope and saws through the beam at the top: TWO.\nBram kneels at the door and picks its lock: ONE.\nBram throws a jug in the air and hits it with a stone: TWO.\nBram sweet-talks the clerk and then asks for the key: TWO."

let risky =
    [ "TWO",
      "two rolls, one after the other: first a hard or risky act that could fail on its own, then another act that builds on it"
      "ONE", "one roll decides it all; any other act in the line is easy, safe, or only how the thing is done" ]

let plain =
    [ "TWO", "two different acts, one after the other, and each of them could go wrong"
      "ONE", "one act that could go wrong; the rest is easy, or tells how it is done" ]

let ask rule question options =
    let lines = options |> List.map (fun (word, means) -> $"{word}: {means}") |> String.concat "\n"
    let text = $"{question}\n{lines}\nAnswer with one word: TWO or ONE."
    (Shared.askOdds engine "gate" rule text [ "TWO"; "ONE" ] ct).Result |> fst

let note =
    "\n\nThis line holds two tries, one after the other, and each can fail. Write both, in order, each with its own intent and its own kind: the first try as if it were all the player wrote, then the second. Whoever the player says does a try is its actor."

let hidden =
    [ "NoRoll"; "TakeRest"; "Impossible"; "UseFeature"; "Cast" ]
    |> List.map (fun name -> typeof<ActionKind>, name)

let split<'T> schema prompt (steps: 'T -> PlannedAction list) world input =
    let result, _, call = (Llm.runJson<'T> engine.Interpreter "Interpretation" schema prompt ct).Result

    match result |> Result.map steps with
    | Ok [ first; second ] ->
        let odds, answer, _ = (SideQuestions.askLink engine world input first second ct).Result

        Some
            {| Steps = [ first; second ]
               Link = answer
               Odds = odds
               Seconds = call.Seconds |}
    | _ -> None

for line in File.ReadAllLines source do
    let saved = Json.deserialize<Saved> line |> Result.defaultWith failwith
    let input = saved.Item.Input
    let isChain = saved.Item.Label.StartsWith "chain"

    match saved.Actions with
    | [ { Kind = kind } as only ] when Chains.isStep kind || (kind.IsAttack && isChain) ->
        let world = Fixtures.world saved.Item.Fixture
        let view = Interpret.view world (Fixtures.pages saved.Item.Fixture)
        let ids = Schema.Ids.ofSeen view.Seen
        let prompt = Prompts.interpretUser view.Slice input + note

        let ownPrompt =
            Prompts.interpretUser view.Slice input
            + $"\n\nIn this line {Slice.name world only.Actor} makes two tries, one after the other, and each can fail. Write both, in order, each with its own intent and its own kind."

        let act = $"{Slice.name world only.Actor}: {only.Intent}"

        let gates =
            [ ask rule $"The player writes: {input}\nHow many rolls does this need?" risky
              ask (rule + examples) $"The player writes: {input}\nHow many rolls does this need?" risky
              ask rule $"The player writes: {input}\nHow many acts in this line could go wrong?" plain
              ask (rule + examples) $"The player writes: {input}\nHow many acts in this line could go wrong?" plain ]

        let splits =
            if isChain || saved.Set = "interpreter-folds" then
                [ split<OwnTries>
                      (Schema.forTypeHiding<OwnTries> hidden ids)
                      ownPrompt
                      (fun tries ->
                          [ tries.FirstTry; tries.SecondTry ]
                          |> List.map (fun one ->
                              { Actor = only.Actor
                                Intent = one.Intent
                                Kind = one.Kind }))
                      world
                      input
                  split<TwoTries>
                      (Schema.forTypeHiding<TwoTries> hidden ids)
                      prompt
                      (fun (tries: TwoTries) -> [ tries.FirstTry; tries.SecondTry ])
                      world
                      input ]
            else
                []

        Jsonl.append
            out
            {| Set = saved.Set
               Item = saved.Item
               Act = act
               Gates = gates
               Splits = splits |}

        printfn "%s | %s" saved.Item.Label input
    | _ -> ()
