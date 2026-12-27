// #560: can code keep a thing or a person off the map? Tries names against the items and people that the world holds, on the 9 labelled things and on every place made since 8 December. No model.
//   dotnet fsi spikes/inner-place-560/things.fsx
#load "../story-bugs/saved.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let bare (name: string) = Regex.Replace(name.ToLowerInvariant().Trim(), @"^(?:the|an|a)\s+", "")
let words (name: string) = Regex.Matches(bare name, "[a-z]{3,}") |> Seq.map _.Value |> List.ofSeq
let last name = words name |> List.tryLast |> Option.defaultValue ""
let labels = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "labels-after.tsv")) |> Array.skip 1 |> Array.map _.Split('\t')
let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> let name = Path.GetFileName folder in name >= "20261208" && name < "2027")
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.map Saved.turns
    |> List.ofSeq

let madeOn (turn: Saved.Turn) = turn.Page.Events |> List.choose (function LocationCreated place when not (turn.Before.Locations.ContainsKey place.Id) -> Some place | _ -> None)
let named (world: World) = Seq.append (world.Items.Values |> Seq.map (fun item -> $"item {item.Name}")) (world.Characters.Values |> Seq.map (fun person -> $"person {person.Name}")) |> List.ofSeq
let bareOf (entry: string) = entry.Substring(entry.IndexOf ' ' + 1)

/// Each place once, with the state as its page ends and as the party goes in (or the last page).
let made =
    [ for turns in all do
          for index, turn in List.indexed turns do
              for nth, place in List.indexed (madeOn turn) do
                  let later = turns |> List.skip index
                  let entering = later |> List.tryFind (fun later -> later.After.PartyLocation = place.Id)
                  let kind = labels |> Array.tryFind (fun row -> row[0] = turn.Run && row[1] = turn.Story && row[2] = string turn.Page.Number && row[4] = string nth) |> Option.map (fun row -> row[5]) |> Option.defaultValue ""
                  {| Turn = turn; Place = place; Kind = kind; Entered = entering.IsSome; At = turn.After; In = (entering |> Option.map _.Before |> Option.defaultValue (List.last later).After) |} ]

printfn "The labelled things: what the state holds with a word of their name, as made | as gone into"
for one in made |> List.filter (fun one -> one.Kind = "thing") do
    let near world = named world |> List.filter (fun entry -> words (bareOf entry) |> List.exists (fun word -> List.contains word (words one.Place.Name))) |> String.concat "; "
    printfn "  %s | %s | %s" one.Place.Name (near one.At) (near one.In)

let rules =
    [ "same name", (fun world (place: Location) -> named world |> List.exists (fun entry -> bare (bareOf entry) = bare place.Name))
      "Slug.isThing, the rule in play", (fun _ (place: Location) -> Slug.isThing place.Name)
      "the place's last word is the thing's last word", (fun world place -> named world |> List.exists (fun entry -> last (bareOf entry) = last place.Name))
      "every word of the thing's name is in the place's", (fun world place -> named world |> List.exists (fun entry -> let thing = words (bareOf entry) in not thing.IsEmpty && thing |> List.forall (fun word -> List.contains word (words place.Name))))
      "every word of the place's name is in the thing's", (fun world place -> named world |> List.exists (fun entry -> let thing = words (bareOf entry) in not (words place.Name).IsEmpty && words place.Name |> List.forall (fun word -> List.contains word thing))) ]
let distinct = made |> List.distinctBy (fun one -> one.Turn.Page.Input, one.Turn.Page.Narration, one.Place.Name)
for name, rule in rules do
    for stage, world in [ "as made", (fun (one: {| At: World; In: World; Entered: bool; Kind: string; Place: Location; Turn: Saved.Turn |}) -> one.At); "by the time they go in", _.In ] do
        let hits = distinct |> List.filter (fun one -> rule (world one) one.Place)
        printfn "\n%s, %s: %d of %d places; labelled %A" name stage hits.Length distinct.Length (hits |> List.filter (fun one -> one.Kind <> "") |> List.countBy _.Kind)
        if name.StartsWith "Slug" then printfn "  gone into on the page itself, so still made: %d" (hits |> List.filter (fun one -> one.At.PartyLocation = one.Place.Id) |> List.length)
        for place, some in hits |> List.countBy (fun one -> bare one.Place.Name) |> List.sortByDescending snd |> List.truncate 45 do printf "%s %d; " place some
printfn ""
