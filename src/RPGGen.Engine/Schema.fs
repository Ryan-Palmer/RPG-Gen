/// JSON Schemas for model output, generated from the F# types so they cannot drift from the unions.
/// The shape matches Json.options (external tags, named fields, unwrapped records and fieldless tags).
/// Ids become enums of the ids that exist this turn; a union case that needs an id kind with no ids
/// (UpdateQuest when there are no quests) is left out, because an empty enum can match nothing.
module RPGGen.Engine.Schema

open System
open System.Collections.Generic
open System.Text.Json.Nodes
open Microsoft.FSharp.Reflection
open FsToolkit.ErrorHandling
open RPGGen.Core

/// The ids the model may refer to this turn.
type Ids =
    { Characters: string list
      Items: string list
      Locations: string list
      Quests: string list }

    static member Empty =
        { Characters = []
          Items = []
          Locations = []
          Quests = [] }

    static member ofWorld(world: World) =
        let live (item: Item) = not (item.Tags.Contains "destroyed")

        { Characters = world.Characters.Keys |> Seq.map Id.character |> Seq.toList
          Items = world.Items.Values |> Seq.filter live |> Seq.map (fun item -> Id.item item.Id) |> Seq.toList
          Locations = world.Locations.Keys |> Seq.map Id.location |> Seq.toList
          Quests = world.Quests.Keys |> Seq.map Id.quest |> Seq.toList }

/// A JSON object with its properties in this order (the order is part of the schema text, and so of the cassette).
let private node (props: (string * JsonNode) list) =
    JsonObject(props |> List.map KeyValuePair) :> JsonNode

let private text (value: string) = JsonValue.Create value :> JsonNode

let private obj (props: (string * JsonNode) list) =
    node
        [ "type", text "object"
          "properties", node props
          "required", JsonArray(props |> List.map (fst >> text) |> List.toArray)
          "additionalProperties", JsonValue.Create false ]

let private typ (typeName: string) = node [ "type", text typeName ]

let private enumOf (values: string list) =
    node [ "type", text "string"; "enum", JsonArray(values |> List.map text |> List.toArray) ]

let private anyOf (schemas: JsonNode list) =
    match schemas with
    | [ one ] -> one
    | many -> node [ "anyOf", JsonArray(List.toArray many) ]

let private isOption (dataType: Type) =
    dataType.IsGenericType && dataType.GetGenericTypeDefinition() = typedefof<option<_>>

let private isList (dataType: Type) =
    dataType.IsGenericType
    && (let definition = dataType.GetGenericTypeDefinition() in definition = typedefof<list<_>> || definition = typedefof<Set<_>>)
    || dataType.IsArray

let private idEnum (ids: Ids) (dataType: Type) =
    if dataType = typeof<CharacterId> then Some ids.Characters
    elif dataType = typeof<ItemId> then Some ids.Items
    elif dataType = typeof<LocationId> then Some ids.Locations
    elif dataType = typeof<QuestId> then Some ids.Quests
    elif dataType = typeof<Place> then Some("here" :: ids.Locations)
    elif dataType = typeof<Destination> then Some("here" :: ids.Locations @ ids.Characters @ ids.Items)
    else None

/// Largest list the model may write (ops per page, actions, items carried by a new character).
let maxItems = 16

/// The schema of a type with these ids, or None when it needs an id kind that has no ids this turn (an empty
/// enum can match nothing). None spreads outward through options, lists and record fields, and drops the
/// union case that holds it.
let rec private schemaOf (ids: Ids) (dataType: Type) : JsonNode option =
    match idEnum ids dataType with
    | Some [] -> None
    | Some values -> Some(enumOf values)
    | None ->
        if dataType = typeof<string> then Some(typ "string")
        elif dataType = typeof<int> || dataType = typeof<int64> || dataType = typeof<uint64> then Some(typ "integer")
        elif dataType = typeof<bool> then Some(typ "boolean")
        elif dataType = typeof<float> || dataType = typeof<float32> || dataType = typeof<decimal> then Some(typ "number")
        elif isOption dataType then
            schemaOf ids (dataType.GetGenericArguments()[0]) |> Option.map (fun inner -> anyOf [ inner; typ "null" ])
        elif isList dataType then
            let item =
                match (if dataType.IsArray then dataType.GetElementType() else dataType.GetGenericArguments()[0]) with
                | null -> failwith $"Schema: no element type for {dataType.FullName}"
                | elementType -> elementType

            // Grammar-enforced cap: Gemma can fall into repeating one op until the output is cut off
            // (DECISIONS 8 Dec). Real pages never needed more than 10.
            schemaOf ids item
            |> Option.map (fun items -> node [ "type", text "array"; "items", items; "maxItems", JsonValue.Create maxItems ])
        elif FSharpType.IsRecord(dataType, true) then
            fieldsObj ids (FSharpType.GetRecordFields(dataType, true))
        elif FSharpType.IsUnion(dataType, true) then
            unionSchema ids dataType
        else
            failwith $"Schema: unsupported type {dataType.FullName}"

and private unionSchema ids unionType =
    let cases = FSharpType.GetUnionCases(unionType, true)

    // Single-case unions wrapping one value are written as the value itself.
    if cases.Length = 1 && cases[0].GetFields().Length = 1 then
        let only = cases[0].GetFields()
        schemaOf ids only[0].PropertyType
    else
        let fieldless = cases |> Array.filter (fun unionCase -> unionCase.GetFields().Length = 0) |> Array.map _.Name |> Array.toList

        let withFields =
            cases
            |> Array.toList
            |> List.filter (fun unionCase -> unionCase.GetFields().Length > 0)
            |> List.choose (fun unionCase ->
                let fields = unionCase.GetFields()

                let body =
                    if fields.Length = 1 && FSharpType.IsRecord(fields[0].PropertyType, true) then
                        schemaOf ids fields[0].PropertyType
                    else
                        fieldsObj ids fields

                body |> Option.map (fun bodySchema -> obj [ unionCase.Name, bodySchema ]))

        // Cases with fields first: the model leans toward whatever is listed first, and the fieldless ones
        // (NoRoll) are the lazy choice.
        match withFields @ (if fieldless.IsEmpty then [] else [ enumOf fieldless ]) with
        | [] -> None
        | all -> Some(anyOf all)

/// A record's (or a case's) fields as an object; None if any field has none.
and private fieldsObj ids (fields: Reflection.PropertyInfo array) =
    fields
    |> Array.toList
    |> List.traverseOptionM (fun field -> schemaOf ids field.PropertyType |> Option.map (fun schema -> field.Name, schema))
    |> Option.map obj

/// The schema for 'T with the given ids, as a JSON string.
let forType<'T> (ids: Ids) =
    match schemaOf ids typeof<'T> with
    | Some schema -> schema.ToJsonString()
    | None -> failwith $"Schema: {typeof<'T>.Name} has no valid shape with these ids"

/// Case names of a union that survive with these ids (for prompts that list the allowed ops).
let casesWithIds<'T> (ids: Ids) =
    FSharpType.GetUnionCases(typeof<'T>, true)
    |> Array.filter (fun unionCase -> unionCase.GetFields() |> Array.forall (fun field -> (schemaOf ids field.PropertyType).IsSome))
    |> Array.map _.Name
    |> Array.toList

/// Three short moves the reader might write next (#43): one bold, one careful, one strange. Offered as chips under the
/// quill and never written into the story. Three named fields, not a list, so the grammar asks for exactly three.
type Suggestions =
    { Bold: string
      Careful: string
      Strange: string }

/// The suggester's schema: the three moves, by name.
let suggestions = forType<Suggestions> Ids.Empty
