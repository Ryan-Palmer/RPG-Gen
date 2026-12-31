/// #582: people whom a page shows and the state names, before any page has told the name. No model.
///   dotnet fsi spikes/unnamed-582/count.fsx <out.txt> <first run, as 20261222>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let out, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

type Met = { Where: string; Person: Character; Plan: bool; Told: int option; Summary: bool; Typed: bool; Pages: int; Words: string }

let ofStory (run: string, story: StoryJudge.Story) =
    let turns = Saved.turns (run, story)
    let pages = story.Pages |> List.truncate (turns.Length + 1)
    if turns.IsEmpty then [] else
    let last = (List.last turns).After
    let plan = PlayersView.ofArc pages
    [ for person in last.Characters.Values do
          if person.Kind = NonPlayer && not (last.Party |> List.contains person.Id) && Names.isNamedPerson person.Name then
              let isThere (world: World) = world.Characters.TryFind person.Id |> Option.exists (fun one -> one.Location = world.PartyLocation && not (one.Tags.Contains "hidden"))
              match turns |> List.tryFind (fun turn -> isThere turn.After) with
              | Some turn when not (turn.Before.Characters.ContainsKey person.Id) ->
                  let tells (text: string) = PlayersView.opensPerson turn.After person text
                  let from = turns |> List.skipWhile (fun one -> one.Page.Number < turn.Page.Number)
                  let isBefore = pages |> List.takeWhile (fun page -> page.Number < turn.Page.Number) |> List.exists (fun page -> tells page.Narration)
                  { Where = $"{run} {story.Scenario}/{story.Seed} p{turn.Page.Number}"
                    Person = turn.After.Characters[person.Id]
                    Plan = plan.Contains(EntityRef.Character person.Id)
                    Told = if isBefore then Some 0 else from |> List.tryFindIndex (fun one -> tells one.Page.Narration)
                    Summary = tells turn.Page.Summary
                    Typed = tells turn.Page.Input
                    Pages = from.Length
                    Words = turn.Page.Narration }
              | _ -> () ]

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
    |> Array.Parallel.collect (fun run ->
        try
            match StoryJudge.readStories run with
            | Ok found -> found |> List.collect (fun story -> try ofStory (Path.GetFileName run, story) with _ -> []) |> List.toArray
            | Error _ -> [||]
        with _ -> [||])
    |> Array.distinctBy (fun met -> met.Person.Name, met.Words)

for plan in [ false; true ] do
    let some = all |> Array.filter (fun met -> met.Plan = plan)
    let late = some |> Array.filter (fun met -> met.Told <> Some 0)
    printfn $"plan {plan}: {some.Length} met with a name; {late.Length} not named on the page they come; of these the summary names {late |> Array.filter _.Summary |> _.Length}, the player's line {late |> Array.filter _.Typed |> _.Length}; named later {late |> Array.filter _.Told.IsSome |> _.Length}, never {late |> Array.filter _.Told.IsNone |> _.Length}"
    printfn $"""  pages until named: {late |> Array.choose _.Told |> Array.countBy id |> Array.sort |> Array.truncate 12 |> Array.map string |> String.concat " "}"""

// Only those with a name of their own: "Silas", not "Smuggler".
let own = all |> Array.filter (fun met -> not (PlayersView.ownNames met.Person.Name).IsEmpty)
for plan in [ false; true ] do
    let some = own |> Array.filter (fun met -> met.Plan = plan)
    let late = some |> Array.filter (fun met -> met.Told <> Some 0)
    printfn $"OWN NAME, plan {plan}: {some.Length} met; {late.Length} not named on the page they come; summary {late |> Array.filter _.Summary |> _.Length}; named later {late |> Array.filter _.Told.IsSome |> _.Length}; never {late |> Array.filter _.Told.IsNone |> _.Length}"
    let names = late |> Array.map _.Person.Name |> Array.countBy id |> Array.sortByDescending snd |> Array.truncate 130 |> Array.map (fun (name, count) -> $"{name} {count}")
    printfn "  %s" (String.concat "; " names)

let rng = Random 7
File.WriteAllLines(out, all |> Array.filter (fun met -> (PlayersView.ownNames met.Person.Name).Count > 0 && met.Told <> Some 0) |> Array.sortBy (fun _ -> rng.Next()) |> Array.truncate 40
    |> Array.map (fun met -> $"## {met.Where}\nNAME {met.Person.Name}\nCONCEPT {met.Person.Concept}\nVISUAL {met.Person.Visual}\nDESC {met.Person.Description}\nTOLD {met.Told} SUMMARY {met.Summary}\n{met.Words}\n"))
