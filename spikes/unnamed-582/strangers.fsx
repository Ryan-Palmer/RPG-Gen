/// #582: whom the book now calls by their look (Core/Strangers.fs), over saved stories. No model.
///   dotnet fsi spikes/unnamed-582/strangers.fsx <out.txt> <first run>
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let out, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

type Seen = { Where: string; Name: string; Called: string; Visual: string; Pages: int; Met: int; After: string }

let ofStory (run: string, story: StoryJudge.Story) =
    let turns = Saved.turns (run, story)
    // Whom the book shows on each page, and whom of them as a stranger.
    let shown =
        [ for turn in turns do
              let pages = turn.Earlier @ [ turn.Page ]
              let players = PlayersView.world pages turn.After
              let strangers = Strangers.ofStory pages turn.After
              for person in PlayersView.present players do
                  if person.Kind = NonPlayer && not (List.contains person.Id players.Party) then
                      person, turn.Page.Number, strangers.Called.TryFind person.Id ]
    shown
    |> List.groupBy (fun (person, _, _) -> person.Id)
    |> List.map (fun (id, all) ->
        let called = all |> List.choose (fun (_, page, called) -> called |> Option.map (fun called -> page, called))
        let person, _, _ = List.last all
        let page = match called with (page, _) :: _ -> page | [] -> 0
        { Where = $"{run} {story.Scenario}/{story.Seed} p{page}"; Name = person.Name; Called = called |> List.tryHead |> Option.map snd |> Option.defaultValue ""
          Visual = person.Visual; Pages = called.Length; Met = all.Length
          After = if called.Length = all.Length then "never told" else "told" })

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, first) >= 0)
    |> Array.Parallel.collect (fun run ->
        try
            match StoryJudge.readStories run with
            | Ok found -> found |> List.collect (fun story -> try ofStory (Path.GetFileName run, story) with _ -> []) |> List.toArray
            | Error _ -> [||]
        with _ -> [||])

let strangers = all |> Array.filter (fun one -> one.Called <> "")
printfn $"""{all.Length} people shown beside the party; {strangers.Length} as strangers at first; {strangers |> Array.filter (fun one -> one.After = "told") |> _.Length} told later; person-pages {all |> Array.sumBy _.Met}, as strangers {strangers |> Array.sumBy _.Pages}"""
printfn $"""pages as a stranger: {strangers |> Array.countBy _.Pages |> Array.sort |> Array.truncate 12 |> Array.map string |> String.concat " "}"""
printfn $"""called 'the stranger': {strangers |> Array.filter (fun one -> one.Called.EndsWith "stranger") |> _.Length}"""
File.WriteAllLines(out, strangers |> Array.distinctBy (fun one -> one.Name, one.Visual) |> Array.sortBy _.Name |> Array.map (fun one -> $"{one.Name} => {one.Called} | {one.Visual} | {one.Where} {one.After} {one.Pages}/{one.Met}"))

// The stories played by hand: numbers only.
let mine =
    Directory.GetDirectories "I:/Repos/RPGGen/stories"
    |> Array.collect (fun folder ->
        let path = Path.Combine(folder, "pages.jsonl")
        if not (File.Exists path) then [||] else
        try
            let pages = RPGGen.Engine.Store.load (RPGGen.Engine.Store.StoriesRoot "I:/Repos/RPGGen/stories") (Path.GetFileName folder) |> function Ok story -> story.Pages | Error _ -> []
            [| for count in 2 .. pages.Length do
                 let some = List.truncate count pages
                 (Strangers.ofStory some (Evolve.ofPages some)).Called.Count |]
        with error -> [||])
printfn $"stories played by hand: {mine.Length} pages, {mine |> Array.filter ((<) 0) |> _.Length} with a stranger among those met"
