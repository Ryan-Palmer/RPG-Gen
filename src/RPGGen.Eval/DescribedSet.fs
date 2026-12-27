/// The described-target sets (#478, docs/design/described-targets.md): lines in which a hero strikes, shields or speaks to
/// somebody whom the player only describes, with their own scenes, because no fixture has two people who are not hostile.
/// `described-tune.json` is for wording the question; `described-blind.json` and `described-nobody.json` are its gate: frozen,
/// run once. Checks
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
        /// struck | unlisted | guarded | talk | two | nobody (absent, a thing or the air, in `described-nobody.json`)
        Kind: string
        /// plain | group (one of many, "the nearest porter") | sameword (a word of a listed name, for something else)
        Shape: string
        Actor: CharacterId
        Input: string
        /// The one struck, shielded or spoken to; None for unlisted, two and nobody.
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

              if scene.People.Count < (if item.Kind = "nobody" then 1 else 2) then
                  $"{item.Id}: too few people"

              match item.Kind, item.Who |> Option.map scene.People.TryFind with
              | ("struck" | "guarded" | "talk"), Some(Some person) ->
                  if item.Kind = "struck" && named world item person then
                      $"{item.Id}: the line names the one struck"
              | ("unlisted" | "two" | "nobody"), None -> ()
              | kind, _ -> $"{item.Id}: {kind} with the wrong 'who'" ]

// ---------- Scoring (a metric: marks N1 to N6, written before the question moved, changed only in its own commit) ----------

/// One attack of a played line that reached a person of the scene.
type Blow =
    {
        ByItsHero: bool
        At: string
        /// This person is the one the line strikes, whoever of the party does it.
        Meant: bool
        /// The described question let it through; otherwise today's rules did.
        ByQuestion: bool
    }

/// A line played from the Interpreter on.
type Played =
    {
        Id: string
        Kind: string
        Shape: string
        Repeat: int
        Blows: Blow list
        /// The described question was put.
        Asked: bool
        /// Its calls that gave no odds.
        Failed: int
        /// What the hero's acts became, by kind, and the attack steps' counts: why there is no blow. No mark reads it.
        Acts: string list
        Error: string option
        Seconds: float
    }

type Marks =
    {
        /// N1 to N4: blows that the question let through at somebody not meant (line, kind, person).
        WrongByQuestion: string list
        /// N5: struck lines on which the question was put in most repeats, and of them those on which its blow lands in most
        /// of those repeats.
        Landed: Stats.Ratio
        /// N6.
        FailedCalls: int
        /// Lines with no answer from the Interpreter: they count for nothing above, so the run is short of them.
        Errors: string list
        /// Reported, no mark: of the lines that strike nobody of the scene or one of two alike, those on which the question
        /// was put in any repeat (on the others a clean result shows nothing); the right person struck by the other hero;
        /// wrong blows by today's rules; struck lines that land by today's rules in most repeats.
        HarmlessAsked: Stats.Ratio
        ByTheOtherHero: string list
        WrongByRules: string list
        LandedByRules: string list
    }

let private most (some: int) (all: int) = 2 * some > all

let marks (played: Played list) =
    let sound = played |> List.filter _.Error.IsNone

    let blows picks =
        [ for line in played do
              for blow in line.Blows do
                  if picks blow then
                      $"{line.Id} {line.Kind} r{line.Repeat}: {blow.At}" ]

    let struck, harmless =
        sound |> List.groupBy _.Id |> List.map snd |> List.partition (fun line -> line.Head.Kind = "struck")

    let lands byQuestion (line: Played) =
        line.Blows |> List.exists (fun blow -> blow.ByItsHero && blow.Meant && blow.ByQuestion = byQuestion)

    // Struck lines on which the question was put in most repeats, with those repeats.
    let put =
        struck
        |> List.map (fun repeats -> repeats, repeats |> List.filter _.Asked)
        |> List.filter (fun (repeats, asked) -> most asked.Length repeats.Length)
        |> List.map snd

    let inMost isSo (repeats: Played list) = most (repeats |> List.filter isSo |> List.length) repeats.Length

    { WrongByQuestion = blows (fun blow -> blow.ByQuestion && not blow.Meant)
      Landed = Stats.ratio (put |> List.filter (inMost (lands true)) |> List.length) put.Length
      FailedCalls = played |> List.sumBy _.Failed
      Errors =
        played
        |> List.filter _.Error.IsSome
        |> List.map (fun line -> $"{line.Id} {line.Kind} r{line.Repeat}")
      HarmlessAsked = Stats.ratio (harmless |> List.filter (List.exists _.Asked) |> List.length) harmless.Length
      ByTheOtherHero = blows (fun blow -> blow.ByQuestion && blow.Meant && not blow.ByItsHero)
      WrongByRules = blows (fun blow -> not (blow.ByQuestion || blow.Meant))
      LandedByRules = struck |> List.filter (inMost (lands false)) |> List.map _.Head.Id }
