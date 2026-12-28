// #560, part 2: what a reader and the question are shown of each place, from its key. No model.
//   dotnet fsi spikes/inner-place-560/cards.fsx <keys.tsv> <out.jsonl>     (keys: run, story, page, nth in columns "run story page nth", or labels-after.tsv)
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core

let keys, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let one (text: string) = Regex.Replace(text, @"\s+", " ").Trim()
let lines = File.ReadAllLines keys |> Array.map _.Split('\t')
let column name = lines[0] |> Array.findIndex ((=) name)
let run, story, page, nth = column "run", column "story", column "page", column "nth"

let stories =
    lines[1..]
    |> Array.map (fun row -> row[run])
    |> Array.distinct
    |> Array.collect (fun name ->
        match RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{name}" with
        | Ok found -> found |> List.map (fun story -> (name, $"{story.Scenario}/{story.Seed}"), Saved.turns (name, story)) |> Array.ofList
        | Error error -> failwith error)
    |> Map.ofArray

let cards =
    lines[1..]
    |> Array.mapi (fun index row ->
        let turn = stories[row[run], row[story]] |> List.find (fun turn -> string turn.Page.Number = row[page])
        let made = turn.Page.Events |> List.choose (function LocationCreated place when not (turn.Before.Locations.ContainsKey place.Id) -> Some place | _ -> None) |> List.item (int row[nth])
        let joint = turn.After.Locations[made.Id].Exits |> List.tryPick (fun way -> turn.Before.Locations.TryFind way.To)
        let whole = joint |> Option.defaultValue turn.Before.Locations[turn.Before.PartyLocation]
        let way = turn.After.Locations[whole.Id].Exits |> List.tryFind (fun way -> way.To = made.Id) |> Option.map _.Label |> Option.defaultValue ""
        {| id = index + 1; known = whole.Name; knownText = one whole.Description; made = made.Name; madeText = one made.Description; way = one way
           beat = one turn.Page.Beat; isHere = (whole.Id = turn.Before.PartyLocation); isEntered = (turn.After.PartyLocation = made.Id); isJoined = joint.IsSome; inFight = turn.Before.Combat.IsSome |})

File.WriteAllLines(out, cards |> Array.map JsonSerializer.Serialize)
printfn "%d cards; joined to where the party was %d, entered %d, in a fight %d" cards.Length (cards |> Array.filter _.isHere |> Array.length) (cards |> Array.filter _.isEntered |> Array.length) (cards |> Array.filter _.inFight |> Array.length)
