// docs/design/log-behind-2.md: the signs that the log is behind, each as the note fixed it before it was scored. No model.
//   dotnet fsi spikes/log-behind/signs.fsx <folder in .run with read-S<n>.tsv>
// Writes behind.tsv (each page of the 20 stories), fired.tsv (each speaking of a sign there) and wide.tsv (on every page since 28 December).
// They hold story text: keep them in .run.
#load "drawn.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open Drawn

let folder = fsi.CommandLineArgs |> Array.last
let has (pattern: string) (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)
let bare (world: World) place = StoryArc.bareName (World.placeName world place)

/// The known places that a text names, after these words. A name inside a longer place name does not count.
let named (world: World) (before: string) (text: string) =
    let names = world.Locations.Values |> Seq.map (fun place -> place.Id, bare world place.Id) |> Seq.filter (fun (_, name) -> name.Length > 2) |> Seq.toList

    names
    |> List.filter (fun (_, name) ->
        let text =
            names
            |> List.filter (fun (_, other) -> other.Length > name.Length && other.Contains(name, StringComparison.OrdinalIgnoreCase))
            |> List.fold (fun (text: string) (_, other) -> Regex.Replace(text, Regex.Escape other, "elsewhere", RegexOptions.IgnoreCase)) text

        has $@"{before}(?<!\w){Regex.Escape name}(?!\w)" text)
    |> List.map fst

let spotted = @"\b(?:in|at|on|inside|around)\s+(?:the\s+)?"
let leaving = @"\b(?:leaves?|leaving|out of|from)\s+(?:the\s+)?"
let going = @"\b(?:go|head|walk|return|follow|travel|set out|set off|run|rush|move|continue|hurry|retreat|flee|march|race|dash|climb|make (?:our|their) way|enter|visit|reach|arrive|get to|come)(?:e?s)?\b"

let lastParagraph (text: string) =
    text.ReplaceLineEndings("\n").Split('\n') |> Array.filter (String.IsNullOrWhiteSpace >> not) |> Array.tryLast |> Option.defaultValue ""

/// `pages`: those before this turn. `world`: as it begins. `earlier`: the world before the last of those pages.
let signs (pages: Page list) (earlier: World) (world: World) (input: string) : Map<string, LocationId> =
    let here = world.PartyLocation
    let elsewhere places = places |> List.filter ((<>) here)
    let only places = match places with [ place ] when place <> here -> Some place | _ -> None
    let words = Regex.Replace(input, "\"[^\"]*\"|“[^”]*”", " ")
    let last = List.last pages
    let twoPages = pages |> List.rev |> List.truncate 2

    let a =
        if has going words || input.Contains '?' then None
        else
            match named world spotted words, named world "" words with
            | [ place ], [ whole ] when place = whole -> only [ place ]
            | _ -> None

    let b = named world leaving words |> only

    let c =
        let text = lastParagraph last.Narration
        match named world spotted text, named world "" text with
        | [ place ], [ whole ] when place = whole -> only [ place ]
        | _ -> None

    let d =
        match twoPages with
        | [ one; other ] ->
            let first, second = named world "" one.Narration, named world "" other.Narration
            if List.contains here (first @ second) then None
            else first |> List.filter (fun place -> List.contains place second) |> elsewhere |> function [ place ] -> Some place | _ -> None
        | _ -> None

    let e =
        [ for event in last.Events do
              match event with
              | TagSet(Location place, _) -> place
              | DescriptionUpdated(Location place, _) -> place
              | CharacterMoved(who, place) when earlier.Characters.TryFind who |> Option.exists (fun person -> person.Location = earlier.PartyLocation) -> place
              | _ -> ()
          for refused in last.Rejected do
              match refused.Op with
              | TransferItem(_, Destination place) when world.Locations.ContainsKey(LocationId place) -> LocationId place
              | _ -> () ]
        |> List.distinct
        |> elsewhere
        |> only

    let both one other = match one, other with Some place, Some same when place = same -> Some place | _ -> None

    [ "A", a; "B", b; "C", c; "D", d; "E", e
      "A+C", both a c; "A+D", both a d; "A+E", both a e; "B+C", both b c; "C+D", both c d; "D+E", both d e ]
    |> List.choose (fun (sign, place) -> place |> Option.map (fun place -> sign, place))
    |> Map.ofList

let flat (text: string) = (text.ReplaceLineEndings " ").Replace("\t", " ")

/// Can a rule speak here at all?
let mayAsk (pages: Page list) (world: World) = world.Combat.IsNone && (Road.captors pages).IsEmpty

/// Every hero at one known place, by the reader.
let truth (world: World) (row: string) =
    let cells = row.Split '\t'
    let heroes = cells[2 .. cells.Length - 3] |> Array.filter (fun cell -> cell <> "-" && cell <> "") |> Array.distinct

    match heroes with
    | [| one |] when one.StartsWith "AT " ->
        let name = one.Substring(3).Trim()
        world.Locations.Values |> Seq.tryFind (fun place -> String.Equals(place.Name, name, StringComparison.OrdinalIgnoreCase)) |> Option.map _.Id |> Option.map Ok |> Option.defaultValue (Error $"UNKNOWN {name}")
    | [| one |] -> Error one
    | _ -> Error "parted"

let read =
    [ for index, (name, pages) in List.indexed whole do
          let story = $"S{index + 1:D2}"
          let rows = File.ReadAllLines(Path.Combine(folder, $"read-{story}.tsv"))
          let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
          for number, page in List.indexed pages do
              let before, after = worlds[number], worlds[number + 1]
              let sign = if number > 0 && mayAsk (List.truncate number pages) before then signs (List.truncate number pages) worlds[number - 1] before page.Input else Map.empty
              story, number, page, before, after, truth after rows[number], (if number > 0 then truth before rows[number - 1] else Error "start"), sign ]

let steps (world: World) one other =
    let rec go count (seen: Set<LocationId>) front =
        if Set.contains other front then string count
        elif Set.isEmpty front || count > 6 then "none"
        else
            let next = front |> Seq.collect (fun place -> world.Locations[place].Exits |> List.map _.To) |> Set.ofSeq
            go (count + 1) (seen + front) (next - seen - front)
    go 0 Set.empty (Set.singleton one)

File.WriteAllLines(
    Path.Combine(folder, "behind.tsv"),
    [ for story, number, page, before, after, now, _, _ in read do
          let log = World.placeName after after.PartyLocation
          let state, reader, away =
              match now with
              | Ok place when place = after.PartyLocation -> "agree", log, "0"
              | Ok place -> "BEHIND", World.placeName after place, steps after after.PartyLocation place
              | Error why -> (if why = "parted" then "parted" elif why.StartsWith "UNKNOWN" then why else why.Split(' ')[0]), why, ""
          let moved = if after.PartyLocation <> before.PartyLocation then "moved" else ""
          let how = page.Timings |> Map.filter (fun key count -> count > 0.0 && has "walk|move|press|button|place|gone|stay|arriv|goto|flee|flight" key) |> Map.keys |> String.concat ","
          $"{story}\t{number}\t{state}\t{log}\t{reader}\t{away}\t{moved}\t{how}\t{before.Combat.IsSome || after.Combat.IsSome}\t{flat page.Input}" ]
)

let states = read |> List.countBy (fun (_, _, _, _, after, now, _, _) -> match now with Ok place when place = after.PartyLocation -> "agree" | Ok _ -> "behind" | Error why -> why.Split(' ')[0])
printfn "%A" states

let could = read |> List.filter (fun (_, _, _, before, _, _, was, _) -> match was with Ok place -> place <> before.PartyLocation | _ -> false)
printfn "turns that begin behind: %d" could.Length

let kinds = [ "A"; "B"; "C"; "D"; "E"; "A+C"; "A+D"; "A+E"; "B+C"; "C+D"; "D+E" ]

for kind in kinds do
    let spoke = read |> List.choose (fun (story, number, _, before, _, _, was, sign) -> sign.TryFind kind |> Option.map (fun place -> story, number, (was = Ok place)))
    printfn "%-4s speaks %3d right %3d wrong %3d" kind spoke.Length (spoke |> List.filter (fun (_, _, right) -> right) |> List.length) (spoke |> List.filter (fun (_, _, right) -> not right) |> List.length)

let show place world = World.placeName world place

File.WriteAllLines(
    Path.Combine(folder, "fired.tsv"),
    [ for story, number, page, before, _, _, was, sign in read do
          for kind, place in Map.toList sign do
              let reader = match was with Ok there -> show there before | Error why -> why
              $"{kind}\t{was = Ok place}\t{story}\t{number}\tlog {show before.PartyLocation before}\tsign {show place before}\treader {reader}\t{flat page.Input}" ]
)

let wide =
    Pages.all
    |> List.filter (fun turn -> turn.IsPlay && String.CompareOrdinal(turn.Run, "20261228") >= 0 && mayAsk turn.Earlier turn.Before)

let fired =
    [ for turn in wide do
          let earlier = turn.Earlier |> List.truncate (turn.Earlier.Length - 1) |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
          for kind, place in signs turn.Earlier earlier turn.Before turn.Page.Input |> Map.toList do
              kind, turn, place ]

printfn "wide: %d turns" wide.Length
for kind in kinds do printfn "%-4s %d" kind (fired |> List.filter (fun (found, _, _) -> found = kind) |> List.length)

File.WriteAllLines(
    Path.Combine(folder, "wide.tsv"),
    [ for kind, turn, place in fired do
          let last = List.last turn.Earlier
          $"{kind}\t{turn.Run}\t{turn.Story}\t{turn.Page.Number}\tlog {show turn.Before.PartyLocation turn.Before}\tsign {show place turn.Before}\tIN {flat turn.Page.Input}\tBEFORE {flat last.Narration}" ]
)
