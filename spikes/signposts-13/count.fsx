/// Evening 5, find 13: when code has a person say the way to an event (`WayClue`), could they know it? No model.
///   dotnet fsi spikes/signposts-13/count.fsx <first run> <out.txt> [<stories folder> ...]
#load "../story-bugs/saved.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let first, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let runs =
    Saved.stories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, first) >= 0)
    |> Seq.map (fun (run, story) -> $"{run} {story.Scenario}/{story.Seed}", story.Pages)

let played =
    fsi.CommandLineArgs[3..]
    |> Seq.collect (fun folder ->
        Directory.GetDirectories folder
        |> Seq.choose (fun one ->
            Store.load (Store.StoriesRoot folder) (Path.GetFileName one)
            |> Result.toOption
            |> Option.map (fun story -> $"HAND {Path.GetFileName one}", story.Pages)))

type Sign =
    { Story: string; Number: int; Words: string; Frame: string; Back: bool; Speaker: string
      /// Minutes on foot from the speaker to the place; None: no way that the party knows.
      Minutes: int option
      WasThere: bool; IsRegion: bool; Asked: bool; Input: string; Seen: string }

let frames =
    [ "commotion"; "noises"; "lights moving"; "There was talk"; "That would be"; "tracks"; "scuffs"; "Faint sounds"; "torn cloth"; "road map"; "scratched" ]

/// The player's line puts a question to somebody, by its mark or by a word of asking.
let asks (input: string) =
    input.Contains '?'
    || Regex.IsMatch(input, @"\b(asks?|asking|questions?|inquires?|press(es)?|what|where|who|whether|tell us|find out|learn)\b", RegexOptions.IgnoreCase)

let ofStory (name: string, pages: Page list) =
    let whole = pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
    let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    [ for index, page in List.indexed whole do
          for event in page.Events do
              match event with
              | WayFound(_, words, _) ->
                  let world = worlds[index + 1]
                  let aloud = words.Contains '"'
                  let outside = Cues.outsideQuotes words
                  let speaker =
                      if not aloud then None else
                      world.Characters.Values
                      |> Seq.filter (fun person -> outside.Contains(person.Name, StringComparison.OrdinalIgnoreCase))
                      |> Seq.sortByDescending _.Name.Length |> Seq.tryHead
                  let place =
                      world.Locations.Values
                      |> Seq.filter (fun place -> words.Contains(place.Name, StringComparison.OrdinalIgnoreCase) && place.Id <> world.PartyLocation)
                      |> Seq.sortByDescending _.Name.Length |> Seq.tryHead
                  let minutes =
                      place |> Option.bind (fun place ->
                          Road.journey (Road.known (List.truncate (index + 1) whole) world) world place.Id
                          |> Option.map (fun found -> Road.marching world found))
                  let wasThere =
                      match speaker, place with
                      | Some speaker, Some place ->
                          List.truncate (index + 1) worlds
                          |> List.exists (fun world -> world.Characters.TryFind speaker.Id |> Option.exists (fun one -> one.Location = place.Id))
                      | _ -> false
                  { Story = name; Number = page.Number; Words = words; Back = words.Contains " back"
                    Frame = frames |> List.tryFind words.Contains |> Option.defaultValue "?"
                    Speaker = (if not aloud then "" else speaker |> Option.map _.Name |> Option.defaultValue "?")
                    Minutes = minutes; WasThere = wasThere
                    IsRegion = words.Contains World.farRoad
                    Asked = asks page.Input; Input = page.Input
                    Seen = page.Narration }
              | _ -> () ]

let report label (stories: (string * Page list) seq) =
    let stories = stories |> Seq.toArray
    let all = stories |> Array.Parallel.collect (fun story -> try ofStory story |> List.toArray with error -> [||])
    let all = all |> Array.distinctBy (fun sign -> sign.Words, sign.Seen)
    let said = all |> Array.filter (fun sign -> sign.Speaker <> "")
    let near = said |> Array.filter (fun sign -> not sign.IsRegion)
    printfn $"== {label}: {stories.Length} stories; {all.Length} different signposts, {said.Length} said by a person, {near.Length} of these to a place of the same land"
    printfn $"""frames: {all |> Array.countBy _.Frame |> Array.sortByDescending snd |> Array.map (fun (frame, count) -> $"{frame} {count}") |> String.concat ", "}"""
    let between low high = near |> Array.filter (fun sign -> sign.Minutes |> Option.exists (fun minutes -> minutes >= low && minutes < high))
    printfn $"on foot from the speaker: under 15 min {(between 0 15).Length}, 15-59 min {(between 15 60).Length}, 1-8 h {(between 60 480).Length}, more {(between 480 Int32.MaxValue).Length}, no known way {near |> Array.filter _.Minutes.IsNone |> _.Length}"
    printfn $"the speaker has stood at that place: {near |> Array.filter _.WasThere |> _.Length} of {near.Length}"
    let far = near |> Array.filter (fun sign -> not sign.WasThere && (sign.Minutes |> Option.forall (fun minutes -> minutes >= 60)))
    printfn $"an hour or more away and never there: {far.Length} of {near.Length}"
    printfn $"the player's line asks something: {said |> Array.filter _.Asked |> _.Length} of {said.Length}; asked, and under an hour away or been there: {near |> Array.filter (fun sign -> sign.Asked && (sign.WasThere || sign.Minutes |> Option.exists (fun minutes -> minutes < 60))) |> _.Length} of {near.Length}"
    let perStory = all |> Array.countBy _.Story |> Array.map snd
    printfn $"stories with 2 or more signposts: {perStory |> Array.filter (fun count -> count > 1) |> _.Length}; with one frame twice: {all |> Array.groupBy _.Story |> Array.filter (fun (_, signs) -> signs |> Array.countBy _.Frame |> Array.exists (fun (_, count) -> count > 1)) |> _.Length}"
    all

let one = report "saved runs" runs
let two = report "played by hand" played
File.WriteAllLines(out, Array.append two one |> Array.filter (fun sign -> sign.Speaker <> "") |> Array.map (fun sign -> $"{sign.Story} p{sign.Number} | {sign.Words} | {sign.Minutes} min, was there {sign.WasThere}, asked {sign.Asked} | INPUT {sign.Input.Replace('\n', ' ')} | {sign.Seen.Replace('\n', ' ')}"))
