// #541: for each foe made away from the party (`made.fsx`), what the danger step (#286) did after that page: was the threat question about it,
// did it come in, and if it was not asked, why. No model.
//   dotnet fsi spikes/next-door-541/asked.fsx <made.json> <out.json>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Made = { N: int; Run: string; Story: string; Page: int; Foe: string; Party: string }
type Asked = { N: int; Now: string; IfNamed: string; Came: bool; Left: bool }
let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")

let turnsOf =
    let read (run: string) =
        RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" |> orFail |> List.collect (fun story -> Saved.turns (run, story) |> List.ofSeq)
    let cache = System.Collections.Concurrent.ConcurrentDictionary<string, Saved.Turn list>()
    fun run -> cache.GetOrAdd(run, read)

let asked =
    File.ReadAllText fsi.CommandLineArgs[1]
    |> Json.deserialize<Made list>
    |> orFail
    |> List.map (fun made ->
        let story = turnsOf made.Run |> List.filter (fun one -> one.Story = made.Story)
        let one = story |> List.find (fun one -> one.Page.Number = made.Page)
        let foe = one.Page.Events |> List.pick (function CharacterCreated foe when foe.Name = made.Foe -> Some foe | _ -> None)
        let pages text = one.Earlier @ [ { one.Page with Narration = text } ]

        let ask text =
            let pages = pages text
            match Dangers.question pages with
            | Some(Dangers.Threatens about) when about.Id = foe.Id -> "asked about it"
            | Some(Dangers.Threatens about) -> $"asked about {about.Name}"
            | Some(Dangers.Answered _) -> "a danger is in play"
            | None when not (Dangers.mayBegin pages (Evolve.ofPages pages)) -> "none may begin"
            | None when not (Dangers.mayThreaten foe) -> "it may not threaten"
            | None -> "no fit foe"

        { N = made.N
          Now = ask one.Page.Narration
          IfNamed = ask $"{one.Page.Narration} {foe.Name}."
          // Where it stands as the next page begins: the plot step's events are in the page.
          Came = one.After.Characters[foe.Id].Location = one.After.PartyLocation || (story |> List.exists (fun next -> next.Page.Number = made.Page + 1 && next.Before.Characters[foe.Id].Location = next.Before.PartyLocation))
          Left = foe.Location = one.Before.PartyLocation && one.Before.PartyLocation <> one.After.PartyLocation })

File.WriteAllText(fsi.CommandLineArgs[2], Json.serialize asked)
