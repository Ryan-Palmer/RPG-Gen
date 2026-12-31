// #425, offline and read-only: every new character a saved story page made while somebody the party has met, alive and not a
// hero, was in that place already, or was made at most three pages before with the same name, met or not. Counts by shape; the
// pairs, with their pages, go to the ignored file named.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/made-twice-425/pairs.fsx <pairs.json> <folder of runs> [<first run stamp>]
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let since = fsi.CommandLineArgs |> Array.tryItem 3 |> Option.defaultValue "2026"

let words (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]{4,}") |> Seq.map _.Value |> Set.ofSeq

type Side = { Id: string; Name: string; Concept: string; Look: string; Block: string; Attitude: string; Pronouns: string }

type Pair =
    { Run: string
      Story: string
      Page: int
      FirstPage: int
      First: Side
      Made: Side
      SameName: bool
      SameBlock: bool
      SamePlace: bool
      /// Words of four letters or more that both share, in name, concept and look.
      Shared: string list
      /// The answer also changes the first one's text on this page.
      Rewritten: bool
      /// How many this page makes with the new one's name.
      Together: int
      Round: bool
      /// The first one has a name of their own ("Barnaby"), not a kind or a role ("Gondolier").
      FirstNamed: bool
      MadeNamed: bool
      SameLook: bool
      /// The first one stood hurt when the new one came, whole.
      FirstHurt: bool
      /// A fight on this page or later has both against the party.
      BothFought: bool
      Said: string
      /// The answer itself: its beat, and how it describes the new one.
      Beat: string
      Described: string
      /// How many of that name, alive and not heroes, the world held before.
      Known: int
      DownsLater: int
      /// The other ops of the answer that name the first one's id, or the new one's.
      OnFirst: string list
      OnMade: string list
      Told: string
      ToldBefore: string }

let side (person: Character) =
    { Id = Id.character person.Id
      Name = person.Name
      Concept = person.Concept
      Look = person.Visual
      Block = person.StatBlock |> Option.defaultValue "-"
      Attitude = string person.Attitude
      Pronouns = person.Pronouns |> Option.map string |> Option.defaultValue "-" }

let naming (page: Page) (person: Character) =
    page.Requested
    |> List.filter (fun op -> not op.IsCreateCharacter)
    |> List.map Json.serialize
    |> List.filter (fun op -> op.Contains $"\"{Id.character person.Id}\"")

let kindName (name: string) = Regex.Replace(Names.nameKey name, @"\s*\d+$", "")

let pairsOf run story (pages: Page list) =
    /// The foes of each fight, with the page it began on.
    let fights =
        pages
        |> List.collect (fun page ->
            Evolve.pageEvents page
            |> List.choose (function
                | FightBegan fight ->
                    Some(
                        page.Number,
                        fight.Order
                        |> List.filter (fun one -> one.Side = FoeSide)
                        |> List.map _.Id
                        |> Set.ofList
                    )
                | _ -> None))

    let step (world: World, met: Set<CharacterId>, made: Map<CharacterId, int>, told: string) (page: Page) =
        let events = Evolve.pageEvents page
        let after = Evolve.fold world events

        let created =
            events
            |> List.choose (function
                | CharacterCreated who when who.Kind = NonPlayer -> Some who
                | _ -> None)

        let pairs =
            [ if page.Number > 0 && not world.Party.IsEmpty then
                  for who in created do
                      for first in world.Characters.Values do
                          let since = made.TryFind first.Id |> Option.defaultValue 0
                          let samePlace = first.Location = who.Location
                          let sameName = kindName first.Name = kindName who.Name

                          if
                              first.Kind = NonPlayer
                              && first.Life <> Dead
                              && ((samePlace && met.Contains first.Id) || (sameName && since > 0 && page.Number - since <= 3))
                          then
                              let text (one: Character) = words $"{one.Name} {one.Concept} {one.Visual}"

                              { Run = run
                                Story = story
                                Page = page.Number
                                FirstPage = since
                                First = side first
                                Made = side who
                                SameName = sameName
                                SameBlock = first.StatBlock = who.StatBlock
                                SamePlace = samePlace
                                Shared = Set.intersect (text first) (text who) |> Set.toList
                                Rewritten =
                                  events
                                  |> List.exists (function
                                      | DescriptionUpdated(EntityRef.Character id, _) -> id = first.Id
                                      | _ -> false)
                                Together = created |> List.filter (fun one -> kindName one.Name = kindName who.Name) |> List.length
                                Round = page.Round.IsSome
                                FirstNamed = Names.isNamedPerson first.Name
                                MadeNamed = Names.isNamedPerson who.Name
                                SameLook = Slug.ofName first.Visual = Slug.ofName who.Visual
                                FirstHurt = first.Hp.Current < first.Hp.Max
                                BothFought =
                                  fights
                                  |> List.exists (fun (number, order: Set<CharacterId>) ->
                                      number >= page.Number && order.Contains first.Id && order.Contains who.Id)
                                Said = page.Input
                                Beat = page.Beat
                                Described = who.Description
                                Known =
                                  world.Characters.Values
                                  |> Seq.filter (fun one ->
                                      one.Kind = NonPlayer && one.Life <> Dead && kindName one.Name = kindName who.Name)
                                  |> Seq.length
                                DownsLater =
                                  pages
                                  |> List.filter (fun later -> later.Number >= page.Number)
                                  |> List.collect Evolve.pageEvents
                                  |> List.filter (function
                                      | LifeChanged(id, Down) -> List.contains id world.Party
                                      | _ -> false)
                                  |> List.length
                                OnFirst = naming page first
                                OnMade = naming page who
                                Told = page.Narration
                                ToldBefore = told } ]

        // Met: with the party when the page ends, or made in front of it.
        let here = World.present after |> List.map _.Id |> Set.ofList

        pairs,
        (after,
         Set.union met here,
         created |> List.fold (fun made who -> Map.add who.Id page.Number made) made,
         page.Narration)

    pages |> List.mapFold step (Evolve.empty, Set.empty, Map.empty, "") |> fst |> List.concat

let stories =
    (Directory.GetDirectories fsi.CommandLineArgs[2] |> Array.filter (fun run -> not (run.Contains "sheet-2-")))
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
            |> List.groupBy (fun saved -> $"{saved.Scenario}-s{saved.Seed}")
            |> List.map (fun (story, pages) -> string (Path.GetFileName folder), story, pages |> List.map _.Page |> List.sortBy _.Number)
            |> List.toArray)
    |> Array.toList

// A replay copies the pages before its own, so a page counts once, by the player's words and what was told.
let pairs =
    stories
    |> List.collect (fun (run, story, pages) -> pairsOf run story pages)
    |> List.distinctBy (fun pair -> pair.Said, pair.Told, pair.Made.Name, pair.Made.Look, pair.First.Name, pair.First.Look)

let turns =
    stories
    |> List.collect (fun (run, _, pages) -> pages |> List.filter (fun page -> page.Number > 0) |> List.map (fun page -> run, page))
    |> List.distinctBy (fun (_, page) -> page.Input, page.Narration)

let made =
    turns
    |> List.sumBy (fun (_, page) ->
        page.Events |> List.filter (function CharacterCreated who when who.Kind = NonPlayer -> true | _ -> false) |> List.length)

File.WriteAllText(fsi.CommandLineArgs[1], Json.serialize pairs)

let count test = pairs |> List.filter test
let newOnes (some: Pair list) = some |> List.distinctBy (fun pair -> pair.Run, pair.Story, pair.Page, pair.Made.Id) |> List.length
printfn "%d stories, %d different turn pages, %d new characters" stories.Length turns.Length made
printfn "with somebody met there already: %d pairs, %d new ones" pairs.Length (newOnes pairs)
for name, test in
    [ "same name, same place", (fun pair -> pair.SameName && pair.SamePlace)
      "same name, elsewhere, 3 pages", (fun pair -> pair.SameName && not pair.SamePlace)
      "other name, first one's text rewritten", (fun pair -> not pair.SameName && pair.Rewritten)
      "other name, 3+ shared words", (fun pair -> not pair.SameName && not pair.Rewritten && pair.Shared.Length >= 3)
      "other name, 1-2 shared words", (fun pair -> not pair.SameName && not pair.Rewritten && pair.Shared.Length > 0 && pair.Shared.Length < 3)
      "other name, no shared word", (fun pair -> not pair.SameName && not pair.Rewritten && pair.Shared.IsEmpty) ] do
    let some = count test
    printfn "%-42s %4d pairs %4d new ones, on round pages %d, in groups %d" name some.Length (newOnes some) (some |> List.filter _.Round |> newOnes) (some |> List.filter (fun pair -> pair.Together > 1) |> newOnes)

// The rule of docs/design/made-twice.md, step by step: how many new ones each condition leaves. Recent: since 20 December.
let more =
    Regex(
        @"\b(second|another|two|three|third|four|fifth|several|pair|both|others?|more|pack|companion|twin|also|joins?|joined|reinforcements?|additional|new)\b",
        RegexOptions.IgnoreCase
    )

let steps =
    [ "same name, same place, off a round page", (fun pair -> pair.SameName && pair.SamePlace && not pair.Round)
      "one made, one there before", (fun pair -> pair.Together = 1 && pair.Known = 1)
      "at most 3 pages before", (fun pair -> pair.Page - pair.FirstPage <= 3)
      "no word for a second one", (fun pair -> not (more.IsMatch $"{pair.Beat} {pair.Described} {pair.Made.Concept} {pair.Made.Look}"))
      "not the bare name of a stat block", (fun pair -> (Srd.tryStatBlock (Slug.ofName pair.Made.Name)).IsNone)
      "the same stat block", _.SameBlock ]

let report name (some: Pair list) =
    let recent = some |> List.filter (fun pair -> pair.Run >= "20261220")
    let fought = List.filter _.BothFought >> newOnes
    let hostile = some |> List.filter (fun pair -> pair.First.Attitude = "Hostile" && pair.Made.Attitude = "Hostile")
    let onFirst = some |> List.filter (fun pair -> not pair.OnFirst.IsEmpty)
    let onMade = some |> List.filter (fun pair -> not pair.OnMade.IsEmpty)
    printfn "%-42s %4d (recent %d), both fought %d (%d), both Hostile %d, ops on the first's id %d, on the new one's %d" name (newOnes some) (newOnes recent) (fought some) (fought recent) (newOnes hostile) (newOnes onFirst) (newOnes onMade)

let left =
    steps
    |> List.fold
        (fun some (name, test) ->
            let kept = some |> List.filter test
            report name kept
            kept)
        pairs

for pair in left do
    printfn "  %s %s %d->%d %s" pair.Run pair.Story pair.FirstPage pair.Page pair.Made.Name

let recentMade =
    turns
    |> List.filter (fun (run, _) -> run >= "20261220")
    |> List.sumBy (fun (_, page) ->
        page.Events |> List.filter (function CharacterCreated who when who.Kind = NonPlayer -> true | _ -> false) |> List.length)

printfn "new characters since 20 December: %d" recentMade
printfn "every same name"
pairs |> List.filter _.SameName |> report "  all"

for name, test in [ "stand-offs", (fun (run: string) -> run.Contains "-286-"); "other runs", (fun run -> not (run.Contains "-286-")) ] do
    let recent = turns |> List.filter (fun (run, _) -> run >= "20261220" && test run)
    let some = pairs |> List.filter (fun pair -> pair.SameName && pair.Run >= "20261220" && test pair.Run)
    printfn "since 20 December, %s: %d pages, %d new ones with the same name, both fought %d" name recent.Length (newOnes some) (some |> List.filter _.BothFought |> newOnes)
