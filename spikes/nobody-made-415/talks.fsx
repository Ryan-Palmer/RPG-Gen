// #415, offline and read-only: how often a saved story page has the party talk to somebody, and whether the state holds anyone
// the player's words could mean. Prints counts; the pages go to the (ignored) file named, for a blind reader.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/nobody-made-415/talks.fsx <talks.json> <folder of runs> [<first run stamp>]
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let since = fsi.CommandLineArgs |> Array.tryItem 3 |> Option.defaultValue "2026"

/// The player's words are talk. Wide on purpose: a reader judges what is found.
let talk =
    Regex(
        @"\b(asks?|tells?|says?|speaks?|talks?|calls?|greets?|hails?|questions?|offers?|shows?|thanks?|haggles?|bargains?|persuades?|convinces?|begs?|warns?|invites?|introduces?|shouts?|whispers?|answers?|apologi[sz]es?|demands?|chats?|listens? to)\b",
        RegexOptions.IgnoreCase
    )

let pointing = Regex(@"\b(him|her|them|he|she|they|you|it)\b", RegexOptions.IgnoreCase)

let words (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]{4,}")
    |> Seq.map (fun found -> found.Value.TrimEnd 's')
    |> Set.ofSeq

/// Whom the state offers for the player's words.
type Meant =
    | Nobody // no living person or beast outside the party is there
    | Named // a word of the player's is in the name, trade or look of one there
    | Pointed // no such word, but a pronoun
    | Other // somebody is there, and nothing in the words points at them

type Later = { Number: int; Input: string; Told: string; Here: string list; Impossible: string list; Made: string list }

type TalkPage =
    { Run: string
      Scenario: string
      Page: int
      Input: string
      Party: string list
      Here: string list
      Meant: string
      /// Somebody was made on the page.
      Made: string list
      Impossible: string list
      Before: string
      Beat: string
      Told: string
      Later: Later list }

let shown (person: Character) = $"{person.Name}: {person.Concept}; {person.Visual}"

let hereIn (world: World) = World.present world |> List.filter (fun person -> person.Life <> Dead && person.Kind = NonPlayer)

let refused (page: Page) =
    page.Actions
    |> List.choose (fun action ->
        match action.Kind with
        | Impossible reason -> Some reason
        | _ -> None)

let talksOf (run: string) (scenario: string) (pages: Page list) =
    let step (world: World) (page: Page) =
        let events = Evolve.pageEvents page
        let after = Evolve.fold world events

        let made =
            events
            |> List.choose (function
                | CharacterCreated who when who.Kind = NonPlayer -> Some who
                | _ -> None)

        // There before the page or after it, those it made left out.
        let here =
            hereIn world @ hereIn after
            |> List.distinctBy _.Id
            |> List.filter (fun person -> made |> List.forall (fun one -> one.Id <> person.Id))

        (page, after, here, made), after

    let steps = pages |> List.mapFold step Evolve.empty |> fst

    steps
    |> List.indexed
    |> List.filter (fun (_, (page, after, _, _)) ->
        page.Number > 0 && page.Round.IsNone && not after.Party.IsEmpty && not (page.Input.StartsWith "/") && talk.IsMatch page.Input)
    |> List.map (fun (index, (page, after, here, made)) ->
        let said = words page.Input

        let meant =
            if here.IsEmpty then Nobody
            elif here |> List.exists (fun person -> not (Set.intersect said (words (shown person))).IsEmpty) then Named
            elif pointing.IsMatch page.Input then Pointed
            else Other

        { Run = run
          Scenario = scenario
          Page = page.Number
          Input = page.Input
          Party = after.Party |> List.choose after.Characters.TryFind |> List.map _.Name
          Here = here |> List.map shown
          Meant = string meant
          Made = made |> List.map shown
          Impossible = refused page
          Before =
            (if index > 0 then
                 let before, _, _, _ = steps[index - 1]
                 before.Narration
             else
                 "")
          Beat = page.Beat
          Told = page.Narration
          Later =
            steps
            |> List.skip (index + 1)
            |> List.truncate 3
            |> List.map (fun (next, _, nextHere, nextMade) ->
                { Number = next.Number
                  Input = next.Input
                  Told = next.Narration
                  Here = nextHere |> List.map shown
                  Impossible = refused next
                  Made = nextMade |> List.map shown }) })

let stories =
    Directory.GetDirectories fsi.CommandLineArgs[2]
    |> Array.sort
    |> Array.filter (fun folder -> string (Path.GetFileName folder) >= since)
    |> Array.Parallel.collect (fun folder ->
        let file = Path.Combine(folder, "pages.jsonl")

        if not (File.Exists file) then
            [||]
        else
            File.ReadLines file
            |> Seq.filter (fun line -> line.Trim() <> "")
            |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
            |> Seq.toList
            |> List.groupBy (fun saved -> saved.Scenario, saved.Seed)
            |> List.map (fun ((scenario, _), pages) ->
                string (Path.GetFileName folder), scenario, pages |> List.map _.Page |> List.sortBy _.Number)
            |> List.toArray)
    |> Array.toList

// A replay copies the pages before its own, so a page counts once, by the player's words and what was told.
let turns =
    stories
    |> List.collect (fun (_, _, pages) -> pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone))
    |> List.distinctBy (fun page -> page.Input, page.Narration)

let talks =
    stories
    |> List.collect (fun (run, scenario, pages) -> talksOf run scenario pages)
    |> List.distinctBy (fun talk -> talk.Input, talk.Told)

File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize talks)
printfn "%d stories, %d different turn pages off a round, %d with words of talk (%d different lines)" stories.Length turns.Length talks.Length (talks |> List.distinctBy _.Input |> List.length)

for meant in [ Nobody; Named; Pointed; Other ] do
    let some = talks |> List.filter (fun talk -> talk.Meant = string meant)
    let none = some |> List.filter (fun talk -> talk.Made.IsEmpty && talk.Impossible.IsEmpty)
    printfn "%-8s %5d pages; made somebody %d, refused %d, neither %d (%d different lines)" (string meant) some.Length (some |> List.filter (fun talk -> not talk.Made.IsEmpty) |> List.length) (some |> List.filter (fun talk -> not talk.Impossible.IsEmpty) |> List.length) none.Length (none |> List.distinctBy _.Input |> List.length)
