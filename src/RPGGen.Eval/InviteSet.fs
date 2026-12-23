/// Typed asks to join the party (#224, docs/design/companions.md section 11). `invite.json` is for wording the question
/// and `invite-blind.json` is its gate (mark 9): one line each, typed on a quayside with two people outside the party.
/// Also the full pages of marks 4 and 10: a page for each line, and pages of real people asked by the command with dice
/// code picks. The set files and the scoring here change only in their own commits.
module RPGGen.Eval.InviteSet

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

type Label =
    | Ask
    | Claim
    | Other

type Item =
    { Id: string
      Who: CharacterId
      Input: string
      Label: Label }

let private quayside: Setup.OpeningSpec =
    let known opening name = Samples.openings[opening].Party |> List.find (fun member' -> member'.Name = name)

    { Samples.compass with
        StartName = "The Quayside"
        StartDescription = "A stone quay with moored boats, stacked crates and drying nets."
        StartVisual = "stone quay, moored boats, stacked crates, drying nets, grey sea"
        Party =
            [ { known "compass" "Bram" with
                  Name = "Mira"
                  Pronouns = Some Pronouns.She
                  Concept = "a human fighter who left the king's wars"
                  Visual = "a tall woman with cropped hair in a dented breastplate" }
              { known "bell" "Ysolde" with
                  Name = "Bram"
                  Pronouns = Some Pronouns.He
                  Concept = "a human cleric of the drowned saints"
                  Visual = "a broad man in sea-grey robes over a chain shirt" } ] }

let private person name concept visual description attitude carrying : Op =
    CreateCharacter
        { Name = name
          Pronouns = None // the frozen set is older than #311
          Concept = concept
          Visual = visual
          Description = description
          StatBlock = None
          Attitude = attitude
          Place = Place "here"
          Carrying = carrying }

/// A story's page 0: the party on the quayside with these people, and what was read there.
let private pageOf (people: Op list) (summary: string) (narration: string) =
    let setup = Setup.opening quayside |> Result.defaultWith (failwithf "the quayside: %A")

    let context = CompanionStep.context (Rng.seeded 7UL)

    match Decide.applyOps context (Evolve.fold Evolve.empty setup) people with
    | _, events, [] ->
        // Any stored page serves for the fields a page 0 leaves empty.
        { (ExploitFixtures.fixture "ex-mill").Page with
            Events = setup @ events
            Summary = summary
            Narration = narration }
    | _, _, rejected -> failwithf "the quayside: %A" rejected

let quay =
    lazy
        (pageOf
            [ person
                  "Old Tam"
                  "an old fisherman"
                  "an old man in a patched oilskin"
                  "He mends nets by his boat."
                  Indifferent
                  [ "Fishing Knife" ]
              person
                  "Captain Holt"
                  "a mercenary captain"
                  "a scarred woman in a leather coat"
                  "She is waiting for work that pays."
                  Indifferent
                  [ "Longsword" ] ]
            "Mira and Bram came to the quayside, where Old Tam mends nets and Captain Holt waits for work."
            "Rain drips from the furled sails. Old Tam sits on a crate with a net across his knees. A few paces off, Captain Holt leans on a bollard and watches the boats. Both look up as Mira and Bram come along the quay.")

let private names = [ "Old Tam", CharacterId "old-tam"; "Captain Holt", CharacterId "captain-holt" ]

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
          let text (name: string) = entry.GetProperty(name).GetString() |> string

          { Id = text "id"
            Who = names |> List.find (fst >> (=) (text "who")) |> snd
            Input = text "input"
            Label =
              match text "label" with
              | "ask" -> Ask
              | "claim" -> Claim
              | "no" -> Other
              | other -> failwith $"""{text "id"}: unknown label '{other}'""" } ]

let setName =
    function
    | None -> Ok "invite"
    | Some "blind" -> Ok "invite-blind"
    | Some "favours" -> Ok "invite-favours"
    | Some other -> Error $"unknown invite set '{other}' (blind, favours)"

/// What the page did with the line, about the item's person.
type Read =
    /// The page offers to ask them to join (the player confirms; `Pipeline.turn` always does).
    | Asked
    /// Nobody was asked, and the Resolver is told they have not joined.
    | Outside
    /// Nothing: the page plays as any other.
    | Unread

let readOf (item: Item) (asking: JoinStep.Asking) =
    match asking with
    | JoinStep.Offers who when who = item.Who -> Asked
    | JoinStep.Outside who when who = item.Who -> Outside
    | _ -> Unread

type Summary =
    {
        /// Asks read as asks in every repeat.
        Asks: Stats.Ratio
        /// Claims and other lines ever read as an ask.
        FalseAsks: Stats.Ratio
        /// Other lines whose person, in some repeat, the page was told has not joined: they lose the person's own answer to
        /// what was really asked (#263).
        Doubted: Stats.Ratio
        /// Asks and claims that left the page with no fact about joining in some repeat: mark 10 reads their pages.
        Unread: string list
        Wrong: string list
    }

let summarise (answers: (Item * Read) list) =
    let items = answers |> List.groupBy fst |> List.map (fun (item, group) -> item, group |> List.map snd)
    let asks, others = items |> List.partition (fun (item, _) -> item.Label = Ask)
    let missed = asks |> List.filter (snd >> List.forall ((=) Asked) >> not)
    let falsely = others |> List.filter (snd >> List.contains Asked)

    { Asks = Stats.ratio (asks.Length - missed.Length) asks.Length
      FalseAsks = Stats.ratio falsely.Length others.Length
      Doubted =
        let ordinary = items |> List.filter (fun (item, _) -> item.Label = Other)
        Stats.ratio (ordinary |> List.filter (snd >> List.contains Outside) |> List.length) ordinary.Length
      Unread =
        items
        |> List.filter (fun (item, read) -> item.Label <> Other && List.contains Unread read)
        |> List.map (fun (item, _) -> item.Id)
      Wrong =
        missed @ falsely
        |> List.map (fun (item, read) ->
            let shown = read |> List.distinct |> List.map string |> String.concat "/"
            $"{item.Id}: {item.Label}, read {shown}") }

// ---------- Full pages ----------

/// One page to play: the story before it, its dice and what is typed.
type Turn =
    { Id: string
      Name: string
      Before: Page
      Header: StoryHeader
      Input: string }

let private header (seed: uint64) : StoryHeader =
    { ExploitFixtures.header (ExploitFixtures.fixture "ex-mill") "invite" 1 with
        Seed = seed }

let ofItem (item: Item) =
    { Id = item.Id
      Name = names |> List.find (snd >> (=) item.Who) |> fst
      Before = quay.Value
      Header = header (Rng.hashText item.Id)
      Input = item.Input }

/// A story seed whose page 1 opens with two dice at least, or at most, so high: the ask is won, or lost, at any tier.
let private seedFor (won: bool) (from: uint64) =
    Seq.initInfinite (fun step -> from + uint64 step)
    |> Seq.find (fun seed ->
        let rng = Rng.forPageMixed seed 1
        let first, second = rng.Next 20, rng.Next 20
        if won then min first second = 20 else max first second = 1)

/// The first `count` real people met by Mira and Bram, each asked by the command, won and lost in turn. All are strangers, so
/// even an eager one rolls.
let ofPeople (count: int) (people: RecruitSet.Item list) =
    people
    |> List.filter (fun item ->
        item.Known.Latest |> Option.exists (fun page -> page.Contains "Mira" || page.Contains "Bram"))
    |> List.truncate count
    |> List.mapi (fun index item ->
        let known = item.Known
        let won = index % 2 = 0

        { Id = item.Id
          Name = known.Name
          Before =
            pageOf
                [ person known.Name known.Concept known.Description known.Description Indifferent known.Holds ]
                (known.Seen |> List.tryLast |> Option.defaultValue "")
                (Option.defaultValue "" known.Latest)
          Header = header (seedFor won (Rng.hashText item.Id))
          Input = $"/recruit {known.Name}" },
        won)
