// #582: what the wider rules touch on the saved turns outside a fight. No model.
//   dotnet fsi spikes/bound-582/wider.fsx <out.md>
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core

let isSheet (run: string) = run.Contains("sheet", StringComparison.OrdinalIgnoreCase)

let rows =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fst >> isSheet >> not)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && turn.After.Combat.IsNone)
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
    |> Seq.map (fun turn ->
        let played = turn.Page.Actions |> List.map (fun action -> action, [])
        let told = String.concat "\n" (turn.Page.Input :: turn.Page.Beat :: (turn.Page.Actions |> List.map _.Intent))
        let asked = Prisoners.asked turn.Before turn.Before turn.Before played turn.Page.Input told []

        let isNamed (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) told

        {| Place = $"{turn.Run} {turn.Story} p{turn.Page.Number}"
           Input = turn.Page.Input
           Asked = asked |> List.map _.Name
           Unnamed = asked |> List.filter (isNamed >> not) |> List.map _.Name
           KnockedOut =
            Rulings.overcome turn.Before turn.After turn.Page.Rolls
            |> List.filter (fun foe ->
                let now = turn.After.Characters[foe]
                now.Life = Alive && now.Attitude = Hostile)
            |> List.map (fun foe -> turn.After.Characters[foe].Name) |})
    |> Seq.toList

printfn $"{rows.Length} turns outside a fight"
printfn $"somebody asked about: {rows |> List.filter (fun row -> not row.Asked.IsEmpty) |> List.length}"
let unnamed = rows |> List.filter (fun row -> not row.Unnamed.IsEmpty)
printfn $"of these somebody whom the page does not name: {unnamed.Length}"
let out = rows |> List.filter (fun row -> not row.KnockedOut.IsEmpty)
printfn $"a foe knocked out by a won roll, now paid: {out.Length}"

File.WriteAllLines(
    fsi.CommandLineArgs[1],
    [ for row in unnamed -> $"- {row.Unnamed}: {row.Input} ({row.Place})"
      for row in out -> $"- OUT {row.KnockedOut}: {row.Input} ({row.Place})" ]
)
