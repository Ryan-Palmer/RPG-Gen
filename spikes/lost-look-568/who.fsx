// #568: who is there on each page where a look was lost and nothing was won, for the readers of who-brief.md, and what code can read of
// their reasons. Not the gate's pages: they stay unread. No model.
//   dotnet fsi spikes/lost-look-568/who.fsx <runs folder> <out folder>     (the sheets hold story text: keep them in .run)
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rows =
    File.ReadAllLines "spikes/lost-look-568/sets.tsv"
    |> Array.map (_.Split('\t'))
    |> List.ofArray
    |> List.filter (fun row -> row[1] = "lost" && row[0] <> "gate")

let turnOf (row: string array) =
    let story =
        StoryJudge.readStories (Path.Combine(runs, row[2]))
        |> Result.defaultWith failwith
        |> List.find (fun story -> $"{story.Scenario}/{story.Seed}" = row[3])
    Saved.turns (row[2], story) |> List.find (fun turn -> turn.Page.Number = int row[4])

/// What code can read, the strongest first: the try is aimed at them; it names them or a thing they hold; they mean the party harm.
let reason (turn: Saved.Turn) (person: Character) =
    let aimed =
        turn.Page.Actions
        |> List.exists (fun action ->
            match action.Kind with
            | Check(_, _, _, _, Some(ObstacleId id)) -> CharacterId id = person.Id
            | Contest(_, opponent, _) -> opponent = person.Id
            | _ -> false)
    let said = turn.Page.Input + " " + (turn.Page.Actions |> List.map _.Intent |> String.concat " ")
    let names (name: string) = said.Contains(name, StringComparison.OrdinalIgnoreCase)
    let held = turn.Before.Items.Values |> Seq.filter (fun item -> item.Holder = HeldBy person.Id) |> Seq.map _.Name
    if aimed then "AIMED"
    elif names person.Name || (person.Name.Split ' ' |> Array.exists (fun word -> word.Length > 3 && names word)) then "NAMED"
    elif held |> Seq.exists names then "THING"
    elif person.Attitude = Hostile then "FOE"
    else "-"

let there =
    [ for index, row in List.indexed rows do
          let turn = turnOf row
          let people =
              PlayersView.present turn.Before
              |> List.filter (fun person -> not (List.contains person.Id turn.Before.Party) && Sheet.canAct person)
          if not people.IsEmpty then $"R{index + 1:D3}", turn, people ]
let page (turn: Saved.Turn) = (List.last turn.Earlier).Narration
let block (id, turn: Saved.Turn, people: Character list) =
    let list = people |> List.map (fun person -> $"- {person.Name}: {person.Concept} ({person.Attitude} to the party)") |> String.concat "\n"
    let tries = turn.Page.Actions |> List.map (fun action -> $"- {action.Intent}") |> String.concat "\n"
    $"## {id}\n\nTHE PAGE BEFORE:\n{page turn}\n\nSAID TO BE THERE:\n{list}\n\nTHE PLAYER WROTE:\n{turn.Page.Input}\n\nTHE TRIES (the looks among them failed):\n{tries}\n"
File.WriteAllText(Path.Combine(out, "who.md"), there |> List.map block |> String.concat "\n")
File.WriteAllText(Path.Combine(out, "who-pages.md"), there |> List.map (fun (id, turn, people) -> block (id, turn, people) + $"\nTHE PAGE THAT ANSWERED:\n{turn.Page.Narration}\n") |> String.concat "\n")
File.WriteAllLines(Path.Combine(out, "who-code.tsv"), [ for id, turn, people in there do for person in people -> $"{id}\t{person.Name}\t{person.Attitude}\t{reason turn person}" ])
printfn $"{rows.Length} pages, {there.Length} with somebody who can act"
