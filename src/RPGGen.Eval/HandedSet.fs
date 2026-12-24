/// The handed sets (#449, docs/design/new-thing-holder.md): plans of a page with one new thing on the ground, labelled with
/// whether somebody in the party has been handed it when the page ends, and who.
module RPGGen.Eval.HandedSet

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

type Reply = { Who: CharacterId; Says: string }

type Item =
    {
        Id: string
        Fixture: string
        Family: string
        Input: string
        Asker: CharacterId
        Beat: string
        /// The person's words (#379), joined to the beat as a saved page has them.
        Reply: Reply option
        Thing: NewItem
        /// The answer's other ops.
        Ops: Op list
        Handed: bool
        /// The member it is given to, when the plan says which.
        Holder: CharacterId option
    }

let setName (name: string option) =
    match name with
    | None -> Ok "handed-tune"
    | Some "blind" -> Ok "handed-blind"
    | Some other -> Error $"unknown handed set '{other}' (use blind, or no --set for the tuning set)"

let load (set: string) : Item list =
    use file = JsonDocument.Parse(File.ReadAllText(SetRun.labelled set))

    [ for entry in file.RootElement.GetProperty("items").EnumerateArray() ->
          let textIn (element: JsonElement) (name: string) = element.GetProperty(name).GetString() |> string
          let text = textIn entry

          let optional (name: string) =
              match entry.TryGetProperty name with
              | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
              | _ -> None

          let parse (name: string) =
              match entry.GetProperty(name).GetRawText() |> Json.deserialize with
              | Ok value -> value
              | Error error -> failwith $"""{set}: {text "id"}: {name}: {error}"""

          { Id = text "id"
            Fixture = text "fixture"
            Family = text "family"
            Input = text "input"
            Asker = CharacterId(text "asker")
            Beat = text "beat"
            Reply =
              optional "reply"
              |> Option.map (fun reply ->
                  { Who = CharacterId(textIn reply "who")
                    Says = textIn reply "says" })
            Thing = parse "thing"
            Ops = parse "ops"
            Handed = entry.GetProperty("handed").GetBoolean()
            Holder = optional "holder" |> Option.map (fun holder -> CharacterId(string (holder.GetString()))) } ]

let made (item: Item) = CreateItem item.Thing

/// The page as the question reads it.
let beat (world: World) (item: Item) =
    match item.Reply with
    | Some reply -> $"{item.Beat} {world.Characters[reply.Who].Name} says: “{reply.Says}”"
    | None -> item.Beat

/// What is wrong with a set, by code.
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

              if not (isHero item.Asker && item.Holder |> Option.forall isHero) then
                  $"{item.Id}: the asker or the holder is not in the party"

              if item.Reply |> Option.exists (fun reply -> not (world.Characters.ContainsKey reply.Who)) then
                  $"{item.Id}: the speaker is not in the fixture"

              if item.Holder.IsSome && not item.Handed then
                  $"{item.Id}: a holder, and not handed over"

              if (Handed.asked world (made item)).IsNone then
                  $"{item.Id}: the thing is not on the ground" ]
