/// #502, no model: the places named by words of going that nobody has told of (`Sought.find`), on every saved page.
///   dotnet fsi spikes/where-we-are/named.fsx <runs> <out.tsv>
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let turns = Saved.stories runs |> Seq.collect Saved.turns |> Seq.filter _.Before.Combat.IsNone |> Seq.toList

let named =
    turns
    |> List.choose (fun turn ->
        let players = PlayersView.world turn.Earlier turn.Before
        Sought.find turn.Earlier players turn.Page.Input |> Option.map (fun name -> turn, name))

let different = named |> List.distinctBy (fun (turn, _) -> turn.Page.Input)
printfn $"pages {turns.Length}, it speaks on {named.Length}, {different.Length} different lines of {turns |> List.distinctBy _.Page.Input |> List.length}"

File.WriteAllLines(out,
    [ for turn, name in different do
          [ turn.Run; turn.Story; string turn.Page.Number; World.placeName turn.Before turn.Before.PartyLocation; name
            World.placeName turn.After turn.After.PartyLocation; turn.Page.Input ]
          |> List.map (fun cell -> Regex.Replace(cell, @"\s+", " ")) |> String.concat "\t" ])
