// How often does code know that nobody is there, and how often is that wrong (docs/design/signs-nobody.md, #383)? No model.
//   dotnet fsi spikes/signs-383/nobody.fsx <runs folder> <first run stamp> <threads.tsv> <out file>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs
let looks = set [ Perception; Investigation; Survival ]

let rolls isWon (turn: Saved.Turn) =
    turn.Page.Rolls
    |> List.exists (function
        | Checked(who, SkillCheck skill, _, _, won) -> won = isWon && looks.Contains skill && List.contains who turn.Before.Party
        | _ -> false)

let isTurn (turn: Saved.Turn) = turn.Page.Round.IsNone && turn.Before.Combat.IsNone

let strangersAt (world: World) place =
    world.Characters.Values
    |> Seq.exists (fun person -> person.Location = place && person.Life <> Dead && not (List.contains person.Id world.Party))

let foesAt (world: World) place =
    world.Characters.Values
    |> Seq.exists (fun person -> person.Location = place && person.Life <> Dead && person.Attitude = Hostile && not (List.contains person.Id world.Party))

let nobodyHere (turn: Saved.Turn) = not (strangersAt turn.Before turn.Before.PartyLocation)

// What takes the bare fact away in the careful form.
let doubts (turn: Saved.Turn) =
    let world = turn.Before
    let place = world.PartyLocation
    [ if world.Locations[place].Exits |> List.exists (fun exit -> strangersAt world exit.To) then "next door"
      if world.Locations[place].Exits |> List.exists (fun exit -> foesAt world exit.To) then "foe next door"
      if (Dangers.live turn.Earlier world).IsSome then "danger"
      if not (StoryArc.atParty world).IsEmpty then "event here"
      if not (Notebook.cluesOnOffer world turn.Page.Number).IsEmpty then "clue"
      if turn.Page.Events |> List.exists _.IsWayFound then "way told" ]

// Somebody outside the party who was not at `place` before the page is there after it.
let comes place (turn: Saved.Turn) =
    let at (world: World) =
        world.Characters.Values
        |> Seq.filter (fun person -> person.Location = place && person.Life <> Dead && not (List.contains person.Id world.Party))
        |> Seq.map _.Id
        |> Set.ofSeq
    not (Set.isEmpty (at turn.After - at turn.Before))

let row (id: string) (story: Saved.Turn list) (turn: Saved.Turn) =
    let place = turn.Before.PartyLocation
    let onPage = comes place turn
    let soon =
        story
        |> List.filter (fun next -> next.Page.Number > turn.Page.Number && next.Page.Number <= turn.Page.Number + 4)
        |> List.takeWhile (fun next -> next.Before.PartyLocation = place)
        |> List.exists (fun next -> comes place next || next.After.Combat.IsSome)
    let flag name isSo = if isSo then name else "-"
    String.concat "\t"
        [ id; turn.Run; turn.Story; string turn.Page.Number
          (if not (isTurn turn) then "fight" elif rolls true turn then "won" elif rolls false turn then "lost" else "no look")
          flag "nobody" (nobodyHere turn)
          (match doubts turn with [] -> "-" | found -> String.concat "," found)
          flag "false" onPage
          flag "soon" soon ]

let everything =
    [ for run, story in Saved.stories args[1] do
          if String.CompareOrdinal(run, args[2]) > 0 then
              let turns = Saved.turns (run, story)
              for turn in turns do
                  if isTurn turn && not (String.IsNullOrWhiteSpace turn.Page.Input) && (rolls true turn || rolls false turn) then
                      turn.Page.Input, row "page" turns turn ]
    |> List.distinctBy fst
    |> List.map snd

let threads =
    [ for index, line in File.ReadAllLines args[3] |> Array.filter _.StartsWith("new") |> Array.indexed do
          let cells = line.Split '\t'
          let story = RPGGen.Eval.StoryJudge.readStories (Path.Combine(args[1], cells[1])) |> Result.defaultWith failwith |> List.find (fun story -> story.Scenario = cells[2] && story.Seed = int cells[3])
          let turns = Saved.turns (cells[1], story)
          for turn in turns do
              if turn.Page.Number >= int cells[4] - 1 && turn.Page.Number <= int cells[5] then
                  row $"T{index + 1:D2}-p{turn.Page.Number}" turns turn ]

File.WriteAllLines(args[4], everything @ threads)
printfn $"{everything.Length} pages, {threads.Length} thread pages"
