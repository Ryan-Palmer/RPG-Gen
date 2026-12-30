/// The picked-up sets (#450, #455, docs/design/picked-up-put-down.md): a player's line and the plan of its page, labelled with
/// where one thing that lay there truly is when the page is over.
module RPGGen.Eval.PickedUpSet

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

type Item =
    { Id: string
      Kind: string // took or stays
      Family: string
      Fixture: string
      Input: string
      Acts: (CharacterId * string) list
      Beat: string
      Name: string
      Description: string
      End: CharacterId option } // None: it lies there still

let setName (name: string option) =
    match name with
    | Some "blind" -> Ok "picked-up-blind"
    | Some "blind-2" -> Ok "picked-up-blind-2"
    | Some "own" -> Ok "picked-up-own"
    | Some other -> Error $"unknown picked-up set '{other}' (use own, blind or blind-2)"
    | None -> Error "picked-up needs --set own|blind|blind-2"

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
            Name = textIn thing "name"
            Description = textIn thing "description"
            End =
              match text "end" with
              | "place" -> None
              | who -> Some(CharacterId who) } ]

/// The fixture's world with the thing lying in it, and the thing.
let scene (item: Item) =
    let world = ExploitFixtures.world item.Fixture

    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let make =
        CreateItem
            { Name = item.Name
              Description = item.Description
              Category = ItemCategory.Gear
              SrdKey = None
              Worth = None
              Destination = Destination "here"
              Quantity = 1 }

    match Decide.applyOps context world [ make ] with
    | after, _, [] -> after, after.Items.Values |> Seq.find (fun thing -> not (world.Items.ContainsKey thing.Id))
    | _, _, rejected -> failwithf "picked-up set: %s in %s is refused: %A" item.Name item.Fixture rejected

let private actions (item: Item) : PlannedAction list =
    item.Acts
    |> List.map (fun (who, does) ->
        { Actor = who
          Intent = does
          Kind = NoRoll "the plan tells it" })

/// Whether play would ask about the thing.
let asked (item: Item) =
    let world, thing = scene item

    PickedUp.asked (fun _ -> true) world (actions item) item.Input []
    |> List.exists (fun found -> found.Id = thing.Id)

/// What is wrong with a set, by code. A thing play would not ask about is no fault of the set: it counts as left there.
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

              if item.Acts |> List.exists (fst >> isHero >> not) then
                  $"{item.Id}: an act of somebody who is no hero"

              match item.Kind, item.End with
              | "took", Some who when isHero who -> ()
              | "stays", None -> ()
              | kind, ending -> $"{item.Id}: {kind}, but it ends {ending}" ]
