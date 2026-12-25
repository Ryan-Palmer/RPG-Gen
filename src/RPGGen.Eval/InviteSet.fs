/// Typed asks to join the party (#224, docs/design/companions.md section 11). `invite.json` is for wording the question
/// and `invite-blind.json` is its gate (mark 9): one line each, typed on a quayside with two people outside the party.
/// `animals.json` and `animals-blind.json` (#319, docs/design/animals.md) are the same for animals in a farmyard, and say
/// whether the words offer food. Also the full pages of marks 4 and 10: a page for each line, and pages of real people asked by the command with dice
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
    {
        Id: string
        Who: CharacterId
        Input: string
        Label: Label
        /// Whether the words offer an animal food; None in the sets of people.
        Food: bool option
    }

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

let private farmyard: Setup.OpeningSpec =
    { quayside with
        StartName = "The Farmyard"
        StartDescription = "A muddy yard between a barn and a low stone house, at dusk."
        StartVisual = "muddy farmyard, thatched barn, low stone house, dusk" }

let private being pronouns block name concept visual description attitude carrying : Op =
    CreateCharacter
        { Name = name
          Pronouns = pronouns
          Concept = concept
          Visual = visual
          Description = description
          StatBlock = block
          Attitude = attitude
          Place = Place "here"
          Carrying = carrying }

let private person = being None None // the quay's frozen set is older than #311
let private animal = being (Some Pronouns.It)

/// A story's page 0: the party at `scene` with these people, and what was read there.
let private pageAt (scene: Setup.OpeningSpec) (people: Op list) (summary: string) (narration: string) =
    let setup = Setup.opening scene |> Result.defaultWith (failwithf "the scene: %A")

    let context = CompanionStep.context (Rng.seeded 7UL)

    match Decide.applyOps context (Evolve.fold Evolve.empty setup) people with
    | _, events, [] ->
        // Any stored page serves for the fields a page 0 leaves empty.
        { (ExploitFixtures.fixture "ex-mill").Page with
            Events = setup @ events
            Summary = summary
            Narration = narration }
    | _, _, rejected -> failwithf "the scene: %A" rejected

let private pageOf = pageAt quayside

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

/// Two strays made as commoners, a wolf with its own block, and a farmer who is nobody's to ask.
let farm =
    lazy
        (pageAt
            farmyard
            [ animal
                  None
                  "Stray Dog"
                  "a hungry stray dog"
                  "a thin brown dog with a torn ear"
                  "It noses about the midden."
                  Indifferent
                  []
              animal
                  None
                  "Old Mare"
                  "a masterless grey mare"
                  "a big-boned grey horse with a frayed halter"
                  "It crops the weeds by the gate."
                  Indifferent
                  []
              animal
                  (Some "wolf")
                  "Grey Wolf"
                  "a lone wolf"
                  "a lean grey wolf"
                  "It watches from the edge of the yard, wary, and does not attack."
                  Indifferent
                  []
              person
                  "Old Tam"
                  "an old farmer"
                  "a stooped man in a sacking apron"
                  "He forks hay by the barn door."
                  Indifferent
                  [ "Pitchfork" ] ]
            "Mira and Bram came at dusk to a farmyard with a stray dog, a masterless mare and a wolf at its edge."
            "The light is going. A thin brown dog noses about the midden, and a grey mare with a frayed halter crops the weeds by the gate. Beyond the wall a lean wolf stands and watches, and comes no nearer. Old Tam leans on his pitchfork as Mira and Bram come into the yard.")

let private names =
    [ "Old Tam", CharacterId "old-tam"
      "Captain Holt", CharacterId "captain-holt"
      "Stray Dog", CharacterId "stray-dog"
      "Old Mare", CharacterId "old-mare"
      "Grey Wolf", CharacterId "grey-wolf" ]

/// Where the set's lines are typed.
let sceneOf (set: string) = if set.StartsWith "animals" then farm.Value else quay.Value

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
              | other -> failwith $"""{text "id"}: unknown label '{other}'"""
            Food =
              match entry.TryGetProperty "food" with
              | true, food -> Some(food.GetBoolean())
              | _ -> None } ]

let setName =
    function
    | None -> Ok "invite"
    | Some "blind" -> Ok "invite-blind"
    | Some "favours" -> Ok "invite-favours"
    | Some("animals" | "animals-blind" as set) -> Ok set
    | Some other -> Error $"unknown invite set '{other}' (blind, favours, animals, animals-blind)"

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

/// The asks of an animal whose food was read right in every repeat, and the ids of the rest.
let summariseFood (answers: (Item * bool) list) =
    let wrong =
        answers
        |> List.filter (fun (item, food) -> item.Food <> Some food)
        |> List.map (fun (item, _) -> item.Id)
        |> List.distinct

    let asked = answers |> List.distinctBy (fun (item, _) -> item.Id) |> List.length
    Stats.ratio (asked - wrong.Length) asked, wrong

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
      Before = (if item.Food.IsSome then farm else quay).Value
      Header = header (Rng.hashText item.Id)
      Input = item.Input }

/// A story seed whose page 1 opens with two dice at least, or at most, so high: the ask is won, or lost, at any tier.
let private seedFor (won: bool) (from: uint64) =
    Seq.initInfinite (fun step -> from + uint64 step)
    |> Seq.find (fun seed ->
        let rng = Rng.forPageMixed seed 1
        let first, second = rng.Next 20, rng.Next 20
        if won then min first second = 20 else max first second = 1)

/// Each animal of the farmyard asked by the command, with food and without, won and lost by its dice (#319, mark 8).
let ofAnimals =
    lazy
        ([ for name in [ "Stray Dog"; "Old Mare"; "Grey Wolf" ] do
               for way in [ "food"; "animal handling" ] do
                   for won in [ true; false ] ->
                       let id = $"{Id.character (snd (names |> List.find (fst >> (=) name)))}-{way}-{won}"

                       { Id = id
                         Name = name
                         Before = farm.Value
                         Header = header (seedFor won (Rng.hashText id))
                         Input = $"/recruit {name} with {way}" },
                       won ])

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
