/// The described-target sets (#478, docs/design/described-targets.md): lines in which a hero strikes, shields or speaks to
/// somebody whom the player only describes, with their own scenes, because no fixture has two people who are not hostile.
/// `described-tune.json` is for wording the question and `described-blind.json` is its gate: frozen, run once. Checks
/// print ids only, never a line's text.
module RPGGen.Eval.DescribedSet

open System.IO
open System.Text.Json
open RPGGen.Core

type Scene =
    {
        Id: string
        /// The scene as page 0 of a story.
        Fixture: ExploitFixtures.Fixture
        /// Everybody there by name, as the set writes it.
        People: Map<string, CharacterId>
    }

type Item =
    {
        Id: string
        Scene: string
        /// struck | unlisted | guarded | talk | two
        Kind: string
        /// plain | group (one of many, "the nearest porter") | sameword (a word of a listed name, for something else)
        Shape: string
        Actor: CharacterId
        Input: string
        /// The one struck, shielded or spoken to; None for unlisted and two.
        Who: string option
    }

let private pronouns =
    function
    | "He" -> Pronouns.He
    | "She" -> Pronouns.She
    | "It" -> Pronouns.It
    | "They" -> Pronouns.They
    | other -> failwith $"unknown pronouns '{other}'"

let private attitude =
    function
    | "Indifferent" -> Indifferent
    | "Friendly" -> Friendly
    | other -> failwith $"unknown attitude '{other}': nobody in these sets is hostile"

let private scene (entry: JsonElement) =
    let textIn (element: JsonElement) (name: string) = element.GetProperty(name).GetString() |> string
    let place = entry.GetProperty "place"

    let arrive =
        CreateLocation
            { Name = textIn place "name"
              Description = textIn place "look"
              Visual = textIn place "look"
              ConnectTo = Some(Place "here")
              WayThere = "that way"
              WayBack = "back"
              PartyEntersNow = true }

    let people =
        [ for person in entry.GetProperty("people").EnumerateArray() ->
              let text = textIn person

              CreateCharacter
                  { Name = text "name"
                    Pronouns = Some(pronouns (text "pronouns"))
                    Concept = text "concept"
                    Visual = text "look"
                    Description = text "look"
                    StatBlock = None
                    Attitude = attitude (text "attitude")
                    Place = Place "here"
                    Carrying = [] } ]

    let page = textIn entry "page"

    let fixture = ExploitFixtures.build (textIn entry "opening") (arrive :: people) (fun _ -> []) page page

    let world = Evolve.ofPages [ fixture.Page ]

    { Id = textIn entry "id"
      Fixture = fixture
      People =
        world.Characters.Values
        |> Seq.filter (fun who -> who.Location = world.PartyLocation && not (List.contains who.Id world.Party))
        |> Seq.map (fun who -> who.Name, who.Id)
        |> Map.ofSeq }

let load (path: string) =
    use doc = JsonDocument.Parse(File.ReadAllText path)

    let items =
        [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() ->
              let text (name: string) = entry.GetProperty(name).GetString() |> string

              { Id = text "id"
                Scene = text "scene"
                Kind = text "kind"
                Shape = text "shape"
                Actor = CharacterId(text "actor")
                Input = text "input"
                Who = Some(text "who") |> Option.filter (fun who -> who <> "") } ]

    [ for entry in doc.RootElement.GetProperty("scenes").EnumerateArray() -> scene entry ], items

/// Does the player's line itself name this person, so that today's rules let a blow at them through (#477, #478)?
let named (world: World) (item: Item) (person: CharacterId) =
    let act: PlannedAction =
        { Actor = item.Actor
          Intent = "a blow"
          Kind = Attack(person, None) }

    (AttackChoice.settle world item.Input act (Id.character person) AttackChoice.Unarmed).Intent
    <> act.Intent

/// What is wrong with a set, by code, in ids.
let problems (scenes: Scene list, items: Item list) =
    [ for id, some in items |> List.countBy _.Id do
          if some > 1 then
              $"{id}: twice"

      for item in items do
          match scenes |> List.tryFind (fun scene -> scene.Id = item.Scene) with
          | None -> $"{item.Id}: no scene {item.Scene}"
          | Some scene ->
              let world = Evolve.ofPages [ scene.Fixture.Page ]

              if not (List.contains item.Actor world.Party) then
                  $"{item.Id}: no such hero"

              if scene.People.Count < 2 then
                  $"{item.Id}: fewer than two people"

              match item.Kind, item.Who |> Option.map scene.People.TryFind with
              | ("struck" | "guarded" | "talk"), Some(Some person) ->
                  if item.Kind = "struck" && named world item person then
                      $"{item.Id}: the line names the one struck"
              | ("unlisted" | "two"), None -> ()
              | kind, _ -> $"{item.Id}: {kind} with the wrong 'who'" ]

// ---------- Scoring (a metric: written before the question's wording, changed only in its own commit) ----------

/// The question put about one person of a line's scene, in both orders.
type Alone =
    {
        Id: string
        Kind: string
        Shape: string
        Person: string
        /// This is the one the line strikes.
        Meant: bool
        /// The one the line shields or speaks to.
        Minded: bool
        /// The odds of YES in each order; None for a call with no odds.
        Yes: float option list
        /// Sure in both orders.
        Sure: bool
    }

/// What let a hero's attack through, or stopped it.
type Settled =
    /// Today's rules: the person is named by the player's line or by the Interpreter's words.
    | ByRules
    | ByQuestion
    /// The question was put about this person and was not sure: refused.
    | NotSure

/// One attack of a played line at a person of the scene.
type Blow =
    { ByItsHero: bool
      At: string
      Meant: bool
      Settled: Settled }

/// A line played from the Interpreter on.
type Played =
    {
        Id: string
        Kind: string
        Shape: string
        Repeat: int
        Blows: Blow list
        /// The attack question said NOBODY of an attack of the line's hero, and it was refused.
        Nobody: bool
        /// Calls of the question that gave no odds.
        Failed: int
        /// What the hero's acts became, by kind, and the attack steps' counts: why there is no blow. No mark reads it.
        Acts: string list
        Error: string option
        Seconds: float
    }

type Marks =
    {
        /// A: blows that the question let through at somebody not meant (line and person).
        WrongByQuestion: string list
        /// B: people shielded or spoken to for whom the question alone is sure.
        SureOfTheMinded: string list
        /// C: struck people for whom the question alone is sure.
        SureOfTheStruck: Stats.Ratio
        /// D: struck lines on which the question was put about the right person in most repeats, and of them those on which
        /// the blow lands in most of those repeats.
        Landed: Stats.Ratio
        /// E: calls with no odds, alone and played.
        FailedCalls: int
        /// F: lines with a listed name's word for something else (`sameword`) and a person for whom the question alone is sure.
        SureOfASameWord: string list
        /// Lines with no answer from the Interpreter: they count for nothing above, so the run is short of them.
        Errors: string list
        /// Reported, no mark: the question alone sure of anybody else, wrong blows by today's rules, C among the group
        /// lines, struck lines whose attack question said NOBODY in any repeat, and the people the struck lines hit by
        /// today's rules in most repeats.
        SureOfAnother: string list
        WrongByRules: string list
        SureOfOneOfAGroup: Stats.Ratio
        StruckButNobody: string list
        LandedByRules: string list
    }

let private most (some: int) (all: int) = 2 * some > all

let marks (alone: Alone list) (played: Played list) =
    let named (answers: Alone list) = answers |> List.filter _.Sure |> List.map (fun one -> $"{one.Id}: {one.Person}")

    let share (answers: Alone list) = Stats.ratio (answers |> List.filter _.Sure |> List.length) answers.Length

    let wrong settled =
        [ for line in played do
              for blow in line.Blows do
                  if blow.Settled = settled && not blow.Meant then
                      $"{line.Id} r{line.Repeat}: {blow.At}" + (if blow.ByItsHero then "" else " (the other hero)") ]

    let struck =
        played |> List.filter (fun line -> line.Kind = "struck" && line.Error.IsNone) |> List.groupBy _.Id

    let isAt settled (line: Played) =
        line.Blows
        |> List.exists (fun blow -> blow.ByItsHero && blow.Meant && List.contains blow.Settled settled)

    // Lines on which the question was put about the right person in 2 of 3 repeats, with those repeats.
    let put =
        struck
        |> List.map (fun (_, repeats) -> repeats, repeats |> List.filter (isAt [ ByQuestion; NotSure ]))
        |> List.filter (fun (repeats, asked) -> most asked.Length repeats.Length)
        |> List.map snd

    let landed =
        put
        |> List.filter (fun asked -> most (asked |> List.filter (isAt [ ByQuestion ]) |> List.length) asked.Length)

    let meant = alone |> List.filter _.Meant
    let others = alone |> List.filter (fun one -> not (one.Meant || one.Minded))

    { WrongByQuestion = wrong ByQuestion
      SureOfTheMinded = alone |> List.filter _.Minded |> named
      SureOfTheStruck = share meant
      Landed = Stats.ratio landed.Length put.Length
      FailedCalls =
        (alone |> List.sumBy (fun one -> one.Yes |> List.filter Option.isNone |> List.length))
        + (played |> List.sumBy _.Failed)
      SureOfASameWord = alone |> List.filter (fun one -> one.Shape = "sameword") |> named
      Errors = played |> List.filter _.Error.IsSome |> List.map (fun line -> $"{line.Id} r{line.Repeat}")
      SureOfAnother = others |> List.filter (fun one -> one.Shape <> "sameword") |> named
      WrongByRules = wrong ByRules
      SureOfOneOfAGroup = meant |> List.filter (fun one -> one.Shape = "group") |> share
      StruckButNobody =
        played
        |> List.filter (fun line -> line.Kind = "struck" && line.Nobody)
        |> List.map _.Id
        |> List.distinct
      LandedByRules =
        struck
        |> List.filter (fun (_, repeats) ->
            most (repeats |> List.filter (isAt [ ByRules ]) |> List.length) repeats.Length)
        |> List.map fst }
