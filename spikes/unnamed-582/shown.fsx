/// #582: what the book shows: people of the people's page with a name of their own that no page, summary or answer had told
/// when the page was read. No model.   dotnet fsi spikes/unnamed-582/shown.fsx <out.txt> <first run>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let out, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let isNamed (name: string) =
    let last = name.Split ' ' |> Array.last
    not (PlayersView.ownNames name).IsEmpty && not (PlayersView.isRole last)

let ofStory (run: string, story: StoryJudge.Story) =
    let turns = Saved.turns (run, story)
    let whole = story.Pages |> List.truncate (turns.Length + 1)
    [ for turn in turns do
          let pages = turn.Earlier @ [ turn.Page ]
          let players = PlayersView.world pages turn.After
          for person in PlayersView.present players do
              if person.Kind = NonPlayer && person.Life = Alive && not (List.contains person.Id players.Party) && isNamed person.Name then
                  let tells (page: Page) =
                      page.Narration :: page.Summary :: (page.Asides |> Option.defaultValue [] |> List.map _.Answer)
                      |> List.exists (PlayersView.opensPerson turn.After person)
                  let isTold = pages |> List.exists tells
                  let isTyped = pages |> List.exists (fun page -> PlayersView.opensPerson turn.After person page.Input)
                  run, story, turn.Page, person, isTold, isTyped ]

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
    |> Array.Parallel.collect (fun run ->
        try
            match StoryJudge.readStories run with
            | Ok found -> found |> List.collect (fun story -> try ofStory (Path.GetFileName run, story) with _ -> []) |> List.toArray
            | Error _ -> [||]
        with _ -> [||])

let key (_, story: StoryJudge.Story, _, person: Character, _, _) = story.Scenario, story.Seed, person.Id, person.Name
let turnsWith = all.Length
let early = all |> Array.filter (fun (_, _, _, _, isTold, _) -> not isTold)
printfn $"{turnsWith} times somebody with an own name stood there on the people's page; {early.Length} times before any page told it; {early |> Array.filter (fun (_, _, _, _, _, isTyped) -> isTyped) |> _.Length} of them the player had typed the name"
printfn $"people: {all |> Array.distinctBy key |> _.Length}, of them shown too early {early |> Array.distinctBy key |> _.Length}"
printfn $"""  {early |> Array.distinctBy key |> Array.countBy (fun (_, _, _, person, _, _) -> person.Name) |> Array.sortByDescending snd |> Array.truncate 90 |> Array.map (fun (name, count) -> $"{name} {count}") |> String.concat "; "}"""
let visuals = early |> Array.distinctBy key
File.WriteAllLines(out, visuals |> Array.map (fun (run, story, page, person, _, _) -> $"{run} {story.Scenario}/{story.Seed} p{page.Number} | {person.Name} | {person.Concept} | {person.Visual}"))
