// #560, part 2: the gate's places, drawn by hash from pages before 24 December that nobody has read for this. Prints counts only; the keys go to gate-keys.tsv (run, story, page, which new place of that page). No model.
//   dotnet fsi spikes/inner-place-560/draw.fsx
//   dotnet fsi spikes/inner-place-560/draw.fsx later      gate-later-keys.tsv: 240 more that the party does not go into on their page, one for each pair of names, no pair of the first gate
#load "../story-bugs/saved.fsx"
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
open RPGGen.Core

let bare (name: string) = Regex.Replace(name.ToLowerInvariant().Trim(), @"^(?:the|an|a)\s+", "")
let hash (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text))

let part = Regex(@"\b(?:interior|inside|within|entrance|doorway|threshold|edge)\b", RegexOptions.IgnoreCase)

type Made = { IsSeen: bool; Run: string; Story: string; Page: int; Nth: int; Pair: string * string; IsEntered: bool; Key: string }

let made =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261208")
    |> Seq.sort
    |> Seq.collect (fun folder -> match RPGGen.Eval.StoryJudge.readStories folder with Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story) | Error _ -> [])
    |> Seq.collect Saved.turns
    |> Seq.collect (fun turn ->
        let news = turn.Page.Events |> List.choose (function LocationCreated place when not (turn.Before.Locations.ContainsKey place.Id) -> Some place | _ -> None)
        [ for nth, place in List.indexed news do
              let joint = turn.After.Locations.TryFind place.Id |> Option.bind (fun place -> place.Exits |> List.tryPick (fun way -> turn.Before.Locations.TryFind way.To))
              match joint with
              // What part 1 stops already is not asked about; nor a road that code makes.
              | Some whole when not (Slug.isInsideOf whole.Name place.Name || Slug.isEdgeOf whole.Name place.Name || Slug.samePlace whole.Name place.Name || place.Name.StartsWith "Roadside") ->
                  // Seen before: rules.fsx printed the places with the name of a thing or a person, names.fsx those with a word for an inside or an edge.
                  let things = Seq.append (turn.After.Items.Values |> Seq.map _.Name) (turn.After.Characters.Values |> Seq.map _.Name) |> Seq.map bare |> Set.ofSeq
                  { IsSeen = things.Contains(bare place.Name) || part.IsMatch place.Name
                    Run = turn.Run; Story = turn.Story; Page = turn.Page.Number; Nth = nth; Pair = (bare whole.Name, bare place.Name)
                    IsEntered = (turn.After.PartyLocation = place.Id); Key = hash $"560|{turn.Page.Input}|{turn.Page.Narration}|{nth}" }
              | _ -> () ])
    |> Seq.distinctBy _.Key
    |> List.ofSeq

let old, seen = made |> List.partition (fun one -> one.Run < "20261224")
let seenPairs = seen |> List.map _.Pair |> Set.ofList
let pool = old |> List.filter (fun one -> not one.IsSeen && not (seenPairs.Contains one.Pair)) |> List.sortBy _.Key |> List.groupBy _.Pair |> List.collect (snd >> List.truncate 2)
printfn "before 24 December: %d places; %d seen in a list; %d not seen, with a pair of names not seen since, at most 2 of a pair; %d of these entered" old.Length (old |> List.filter _.IsSeen |> List.length) pool.Length (pool |> List.filter _.IsEntered |> List.length)
let write file (drawn: Made list) =
    printfn "drawn: %d, %d entered, %d pairs of names, %d scenarios" drawn.Length (drawn |> List.filter _.IsEntered |> List.length) (drawn |> List.distinctBy _.Pair |> List.length) (drawn |> List.distinctBy (fun one -> one.Story.Split('/')[0]) |> List.length)
    File.WriteAllLines(Path.Combine(__SOURCE_DIRECTORY__, file), "run\tstory\tpage\tnth\tentered" :: (drawn |> List.map (fun one -> $"{one.Run}\t{one.Story}\t{one.Page}\t{one.Nth}\t{one.IsEntered}")))

if fsi.CommandLineArgs |> Array.contains "later" then
    let keyOf run story page nth = $"{run}|{story}|{page}|{nth}"
    let gate = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "gate-keys.tsv")) |> Array.map (fun line -> let row = line.Split '\t' in keyOf row[0] row[1] row[2] row[3]) |> Set.ofArray
    let inGate one = gate.Contains(keyOf one.Run one.Story (string one.Page) (string one.Nth))
    let gatePairs = made |> List.filter inGate |> List.map _.Pair |> Set.ofList
    let left = pool |> List.filter (fun one -> not one.IsEntered && not (gatePairs.Contains one.Pair)) |> List.sortBy _.Key |> List.distinctBy _.Pair
    printfn "not entered, no pair of the first gate: %d" left.Length
    write "gate-later-keys.tsv" (List.truncate 240 left)
else
    let entered, others = pool |> List.sortBy _.Key |> List.partition _.IsEntered
    write "gate-keys.tsv" (List.truncate 160 entered @ List.truncate 80 others)
