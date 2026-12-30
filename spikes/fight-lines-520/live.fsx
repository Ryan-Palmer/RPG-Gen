// #520 and #558 on Gemma, through gpu.sh. Rows: label<TAB>hero id<TAB>line. Writes the odds; the lines stay in .run.
//   dotnet fsi spikes/fight-lines-520/live.fsx ready <1..5> <in.tsv> <out.tsv>     (does the player only get ready: #520)
//   dotnet fsi spikes/fight-lines-520/live.fsx fists 0 <in.tsv> <out.tsv>           (a blow with the body in a later round: #558)
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let part, wording, source, out = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]
let engine = Shared.create (new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)) Llm.defaults
let ct = CancellationToken.None
let clock = Diagnostics.Stopwatch.StartNew()

let rows =
    File.ReadAllLines source
    |> Array.filter (String.IsNullOrWhiteSpace >> not)
    |> Array.map (fun line -> let cells = line.TrimEnd('\r').Split '\t' in cells[0], cells[1], cells[2])
    |> List.ofArray

let share answer (odds: Map<string, float> option) =
    odds |> Option.map (fun odds -> $"%.2f{odds |> Map.tryFind answer |> Option.defaultValue 0.0}") |> Option.defaultValue "-"

let write index label (cells: string list) = File.AppendAllText(out, String.Join('\t', $"{index + 1}" :: label :: cells) + "\n")

// ---------- #520: what the words have the hero do with the weapon, asked of a blow that the strike question lets stand ----------

let words = [ "READY"; "STRUCK" ]

let readyQuestion (input: string) (hero: string) (order: string list) =
    let question, ready, struck =
        match wording with
        | 1 ->
            $"What do these words have {hero} do with a weapon?",
            $"only draw it, raise it, aim it or get ready with it, whatever for: somebody who draws a knife to cut a rope has only drawn it",
            $"use it: strike, swing, shoot, throw, bash, charge or fight, or try to, with a weapon, a shield or bare hands"
        | 2 ->
            $"What is {hero}'s own act in these words? What comes after \"to\" may be only what the act is for.",
            $"to draw, raise, lift, aim or hold a weapon, to prepare or to wait, whatever it is for",
            $"to strike, swing, shoot, throw, bash, lunge, rush, charge or fight, or to try to"
        | 4 ->
            $"How far does {hero} get in these words? A try at a blow counts as the blow, whether or not it lands.",
            $"as far as a weapon drawn, raised, aimed or held ready, or {hero} prepares: the blow is still to come",
            $"as far as the blow: {hero} strikes, swings, shoots, throws, bashes, lunges, charges or fights, or attempts or tries to strike"
        | 5 ->
            $"How far does {hero} get in these words?",
            $"only as far as a weapon drawn, raised, aimed or held ready, or {hero} prepares: no blow is made or tried yet",
            $"as far as a blow made or tried: {hero} strikes, shoots, throws, bites, charges, engages, fights, attempts to strike or tries to strike"
        | _ ->
            $"How far does {hero} get in these words?",
            $"as far as a weapon drawn, raised, aimed or held ready, or {hero} prepares: the blow is still to come",
            $"as far as the blow: {hero} strikes, swings, shoots, throws, bashes, lunges, charges or fights, or tries to"

    let options = Map [ "READY", ready; "STRUCK", struck ]

    String.Join(
        "\n",
        [ yield $"The player writes: {input}"
          yield $"If the player writes I or my, that is {hero}. The others' acts do not count."
          yield question
          for word in order do yield $"{word}: {options[word]}"
          yield $"""Answer with one word: {String.concat " or " order}.""" ]
    )

let ready index (label, hero: string, input) =
    let hero = $"{Char.ToUpper hero[0]}{hero[1..]}"
    let ask agent rule words question orders =
        (Shared.askClosed engine agent rule words Shared.everyOrder question orders ct).Result |> List.map fst
    let strike = ask "strikecheck" QuestionPrompts.strikeRule AttackChoice.strikeWords (QuestionPrompts.strikeQuestion input hero) QuestionPrompts.strikeOrders
    let ready = ask "readycheck" QuestionPrompts.strikeRule words (readyQuestion input hero) [ words; List.rev words ]
    write index label [ yield! strike |> List.map (share AttackChoice.NoStrike); yield! ready |> List.map (share "READY") ]

// ---------- #558: the order as the call wrote it, and as it is played after `askBody` ----------

let scene =
    lazy
        (Saved.stories "I:/Repos/RPGGen/evals/runs"
         |> Seq.filter (fun (run, _) -> run = "20261227-194048-hunt2-6")
         |> Seq.collect Saved.turns
         |> Seq.find (fun turn -> turn.Story = "brawl/1" && turn.Page.Number = 2))

let fists index (label, hero: string, input) =
    let scene = scene.Value
    let world = Evolve.fold scene.Before (Throws.returned scene.Before)
    let actor = CharacterId hero
    let result, _, _ = (Interpret.interpretOrders engine world world.Combat.Value (Interpret.view world scene.Earlier) input ct).Result

    let madeWith (actions: PlannedAction list) =
        actions
        |> List.tryPick (fun action ->
            match action.Kind with
            | Attack(_, weapon) when action.Actor = actor -> Some(weapon |> Option.map Id.item |> Option.defaultValue "Unarmed")
            | _ -> None)
        |> Option.defaultValue "no attack"

    let written, played =
        match result with
        | Ok(actions, Some trace) -> madeWith trace.Answer, madeWith actions
        | _ -> "failed", "failed"

    let odds = (Shared.askClosed engine "fistcheck" QuestionPrompts.fistRule AttackChoice.fistWords Shared.everyOrder (QuestionPrompts.fistQuestion input world.Characters[actor].Name) QuestionPrompts.fistOrders ct).Result |> List.map fst

    // The question for the whole line: its share of BODY in the one order that play asks.
    let line = (Shared.askOdds engine "fistcheck" QuestionPrompts.fistRule (QuestionPrompts.anyFistQuestion input AttackChoice.fistWords) AttackChoice.fistWords ct).Result |> fst

    // What the hero's order is when it is no attack.
    let kinds =
        match result with
        | Ok(actions, _) -> actions |> List.filter (fun action -> action.Actor = actor) |> List.map (fun action -> $"%A{action.Kind}".Replace("\n", " "))
        | Error error -> [ $"%A{error}".Replace("\n", " ") ]

    write index label [ hero; yield! odds |> List.map (share AttackChoice.Body); written; played; share AttackChoice.Body line; String.Join(" + ", kinds) ]

File.Delete out
rows |> List.iteri (if part = "ready" then ready else fists)
printfn $"{rows.Length} rows, {clock.Elapsed.TotalMinutes:F2} minutes"
