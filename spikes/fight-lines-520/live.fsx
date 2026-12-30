// #520 and #558 on Gemma, through gpu.sh. Rows: label<TAB>hero id<TAB>line. Writes the odds; the lines stay in .run.
//   dotnet fsi spikes/fight-lines-520/live.fsx ready <1|2|3> <in.tsv> <out.tsv>     (does the player only get ready: #520)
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

// ---------- #558: the fist question, then the attack question on a plain intent ----------

let scene =
    lazy
        (Saved.stories "I:/Repos/RPGGen/evals/runs"
         |> Seq.filter (fun (run, _) -> run = "20261227-194048-hunt2-6")
         |> Seq.collect Saved.turns
         |> Seq.find (fun turn -> turn.Story = "brawl/1" && turn.Page.Number = 2))

let fists index (label, hero: string, input) =
    let scene = scene.Value
    let world = Evolve.fold scene.Before (Throws.returned scene.Before)
    let actor = world.Characters[CharacterId hero]
    let isMine (action: PlannedAction) = action.Actor = actor.Id
    let result, _, _ = (Interpret.interpretOrders engine world world.Combat.Value (Interpret.view world scene.Earlier) input ct).Result
    let orders = result |> Result.map (fst >> List.filter isMine) |> Result.defaultValue []
    let played = orders |> List.tryPick (fun action -> match action.Kind with Attack(target, weapon) -> Some(target, weapon) | _ -> None)
    let odds = (Shared.askClosed engine "fistcheck" QuestionPrompts.fistRule AttackChoice.fistWords Shared.everyOrder (QuestionPrompts.fistQuestion input actor.Name) QuestionPrompts.fistOrders ct).Result |> List.map fst

    // The attack question reads the player's words and a plain intent: the order's own may name a weapon nobody wrote.
    let foe = played |> Option.map fst |> Option.defaultValue (CharacterId "cob-harrow")
    let plain = { Actor = actor.Id; Intent = $"{actor.Name} attacks {world.Characters[foe].Name}"; Kind = Attack(foe, None) }
    let schema =
        Schema.forType<SideQuestions.AttackReply>
            { Schema.Ids.Empty with
                AttackTargets = AttackChoice.offeredTargets world actor |> List.map (_.Id >> Id.character)
                Wielded = AttackChoice.offeredWeapons world actor |> List.map (_.Id >> Id.item) }
    let reply, _ = (Shared.tryJson<SideQuestions.AttackReply> engine.Attacker "AttackReply" schema (Prompts.attackUser world input plain) ct).Result
    let picked = match reply with Ok reply -> (let (WieldId weapon) = reply.Weapon in weapon) | Error _ -> "failed"
    let order = match played with None -> "no attack" | Some(_, None) -> "Unarmed" | Some(_, Some weapon) -> Id.item weapon
    let isBody = Odds.allAtLeast 0.8 AttackChoice.fistWords AttackChoice.Body odds
    let final = if isBody && picked = AttackChoice.Unarmed && played.IsSome then "Unarmed" else order
    write index label [ hero; yield! odds |> List.map (share AttackChoice.Body); picked; order; final ]

File.Delete out
rows |> List.iteri (if part = "ready" then ready else fists)
printfn $"{rows.Length} rows, {clock.Elapsed.TotalMinutes:F2} minutes"
