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
