/// The placed sets (#455, #450, docs/design/picked-up-put-down.md): a player's line and the plan of its page, labelled with
/// where one thing truly is when the page is over.
module RPGGen.Eval.PlacedSet

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

/// A thing of the scene by its id, or a new one with its name, look and place ("here", or a hero's id).
type Thing =
    | Scene of ItemId
    | Added of name: string * description: string * at: string

type Item =
    {
        Id: string
        /// took, let-go, kept or stays: the mark it counts for.
        Kind: string
        Family: string
        Fixture: string
        Input: string
        Acts: (CharacterId * string) list
        Beat: string
        Thing: Thing
        End: Placed.Spot
    }

let setName (name: string option) =
    match name with
    | Some "blind" -> Ok "placed-blind"
    | Some other -> Error $"unknown placed set '{other}' (use blind)"
    | None -> Error "placed needs --set blind"

let load (set: string) : Item list =
    use file = JsonDocument.Parse(File.ReadAllText(SetRun.labelled set))

    [ for entry in file.RootElement.GetProperty("items").EnumerateArray() ->
          let textIn (element: JsonElement) (name: string) = element.GetProperty(name).GetString() |> string
          let text = textIn entry
          let thing = entry.GetProperty "thing"

          { Id = text "id"
            Kind = text "kind"
            Family = text "family"
            Fixture = text "fixture"
            Input = text "input"
            Acts =
              [ for act in entry.GetProperty("acts").EnumerateArray() ->
                    CharacterId(textIn act "who"), textIn act "does" ]
            Beat = text "beat"
            Thing =
              match thing.TryGetProperty "id" with
              | true, id -> Scene(ItemId(string (id.GetString())))
              | _ -> Added(textIn thing "name", textIn thing "description", textIn thing "at")
            End =
              match text "end" with
              | "place" -> Placed.Lies
              | who -> Placed.With(CharacterId who) } ]

/// The fixture's world with the thing in it, the events that put it there, and the thing.
let scene (fixture: string) (thing: Thing) =
    let world = ExploitFixtures.world fixture

    match thing with
    | Scene id -> world, [], world.Items[id]
    | Added(name, description, at) ->
        let context: Decide.Context =
            { Rng = Rng.seeded 7UL
              AttackedThisPage = Set.empty
              Denials = None
              MayStopFighting = Set.empty
              RoundPage = false
              Budget = Decide.Budget.Unchecked }

        let make =
            CreateItem
                { Name = name
                  Description = description
                  Category = ItemCategory.Gear
                  SrdKey = None
                  Worth = None
                  Destination = Destination at
                  Quantity = 1 }

        match Decide.applyOps context world [ make ] with
        | after, events, [] ->
            let made = after.Items.Values |> Seq.find (fun item -> not (world.Items.ContainsKey item.Id))

            after, events, made
        | _, _, rejected -> failwithf "placed set: %s in %s is refused: %A" name fixture rejected

let actions (item: Item) : PlannedAction list =
    item.Acts
    |> List.map (fun (who, does) ->
        { Actor = who
          Intent = does
          Kind = NoRoll "the plan tells it" })

/// Whether play would ask about the thing.
let asked (item: Item) =
    let world, _, thing = scene item.Fixture item.Thing

    Placed.asked world (actions item) item.Input [] |> List.exists (fun found -> found.Id = thing.Id)

/// What is wrong with a set, by code. A thing play would not ask about is no fault of the set: it counts as left where it
/// was.
let problems (items: Item list) =
    [ for id, some in items |> List.countBy _.Id do
          if some > 1 then
              $"{id}: twice"

      for item in items do
          if not (List.contains item.Fixture ExploitFixtures.names) then
              $"{item.Id}: no fixture {item.Fixture}"
          else
              let world = ExploitFixtures.world item.Fixture
              let isHero who = List.contains who world.Party

              if not (List.contains item.Kind [ "took"; "let-go"; "kept"; "stays" ]) then
                  $"{item.Id}: kind {item.Kind}"

              if item.Acts |> List.exists (fst >> isHero >> not) then
                  $"{item.Id}: an act of somebody who is no hero"

              match item.Thing with
              | Scene id when not (world.Items.ContainsKey id) -> $"{item.Id}: no thing {Id.item id}"
              | _ ->
                  let _, _, thing = scene item.Fixture item.Thing

                  match item.Kind, thing.Holder, item.End with
                  | "took", InLocation _, Placed.With who when isHero who -> ()
                  | ("let-go" | "kept"), HeldBy owner, spot when
                      isHero owner && (if item.Kind = "kept" then spot = Placed.With owner else spot = Placed.Lies)
                      ->
                      ()
                  | "stays", InLocation _, Placed.Lies -> ()
                  | kind, holder, spot -> $"{item.Id}: {kind}, but the thing is {holder} and ends {spot}" ]
