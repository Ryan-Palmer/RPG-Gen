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

    static member ofWorld(w: World) =
        let live (i: Item) = not (i.Tags.Contains "destroyed")

        { Characters = w.Characters.Keys |> Seq.map Id.character |> Seq.toList
          Items = w.Items.Values |> Seq.filter live |> Seq.map (fun i -> Id.item i.Id) |> Seq.toList
          Locations = w.Locations.Keys |> Seq.map Id.location |> Seq.toList
          Quests = w.Quests.Keys |> Seq.map Id.quest |> Seq.toList }

/// A JSON object with its properties in this order (the order is part of the schema text, and so of the cassette).
let private node (props: (string * JsonNode) list) =
    JsonObject(props |> List.map KeyValuePair) :> JsonNode

let private text (s: string) = JsonValue.Create s :> JsonNode

let private obj (props: (string * JsonNode) list) =
    node
        [ "type", text "object"
          "properties", node props
          "required", JsonArray(props |> List.map (fst >> text) |> List.toArray)
          "additionalProperties", JsonValue.Create false ]

let private typ (t: string) = node [ "type", text t ]

let private enumOf (values: string list) =
    node [ "type", text "string"; "enum", JsonArray(values |> List.map text |> List.toArray) ]

let private anyOf (schemas: JsonNode list) =
    match schemas with
    | [ one ] -> one
    | many -> node [ "anyOf", JsonArray(List.toArray many) ]

let private isOption (t: Type) =
    t.IsGenericType && t.GetGenericTypeDefinition() = typedefof<option<_>>

let private isList (t: Type) =
    t.IsGenericType
    && (let d = t.GetGenericTypeDefinition() in d = typedefof<list<_>> || d = typedefof<Set<_>>)
    || t.IsArray

let private idEnum (ids: Ids) (t: Type) =
    if t = typeof<CharacterId> then Some ids.Characters
    elif t = typeof<ItemId> then Some ids.Items
    elif t = typeof<LocationId> then Some ids.Locations
    elif t = typeof<QuestId> then Some ids.Quests
    elif t = typeof<Place> then Some("here" :: ids.Locations)
    elif t = typeof<Destination> then Some("here" :: ids.Locations @ ids.Characters @ ids.Items)
    else None

/// Largest list the model may write (ops per page, actions, items carried by a new character).
let maxItems = 16

/// The schema of a type with these ids, or None when it needs an id kind that has no ids this turn (an empty
/// enum can match nothing). None spreads outward through options, lists and record fields, and drops the
/// union case that holds it.
let rec private schemaOf (ids: Ids) (t: Type) : JsonNode option =
    match idEnum ids t with
    | Some [] -> None
    | Some values -> Some(enumOf values)
    | None ->
        if t = typeof<string> then Some(typ "string")
        elif t = typeof<int> || t = typeof<int64> || t = typeof<uint64> then Some(typ "integer")
        elif t = typeof<bool> then Some(typ "boolean")
        elif t = typeof<float> || t = typeof<float32> || t = typeof<decimal> then Some(typ "number")
        elif isOption t then
            schemaOf ids (t.GetGenericArguments()[0]) |> Option.map (fun inner -> anyOf [ inner; typ "null" ])
        elif isList t then
            let item =
                match (if t.IsArray then t.GetElementType() else t.GetGenericArguments()[0]) with
                | null -> failwith $"Schema: no element type for {t.FullName}"
                | e -> e

            // Grammar-enforced cap: Gemma can fall into repeating one op until the output is cut off
            // (DECISIONS 8 Dec). Real pages never needed more than 10.
            schemaOf ids item
            |> Option.map (fun items -> node [ "type", text "array"; "items", items; "maxItems", JsonValue.Create maxItems ])
        elif FSharpType.IsRecord(t, true) then
            fieldsObj ids (FSharpType.GetRecordFields(t, true))
        elif FSharpType.IsUnion(t, true) then
            unionSchema ids t
        else
            failwith $"Schema: unsupported type {t.FullName}"

and private unionSchema ids t =
    let cases = FSharpType.GetUnionCases(t, true)

    // Single-case unions wrapping one value are written as the value itself.
    if cases.Length = 1 && cases[0].GetFields().Length = 1 then
        let only = cases[0].GetFields()
        schemaOf ids only[0].PropertyType
    else
        let fieldless = cases |> Array.filter (fun c -> c.GetFields().Length = 0) |> Array.map _.Name |> Array.toList

        let withFields =
            cases
            |> Array.toList
            |> List.filter (fun c -> c.GetFields().Length > 0)
            |> List.choose (fun c ->
                let fields = c.GetFields()

                let body =
                    if fields.Length = 1 && FSharpType.IsRecord(fields[0].PropertyType, true) then
                        schemaOf ids fields[0].PropertyType
                    else
                        fieldsObj ids fields

                body |> Option.map (fun b -> obj [ c.Name, b ]))

        // Cases with fields first: the model leans toward whatever is listed first, and the fieldless ones
        // (NoRoll) are the lazy choice.
        match withFields @ (if fieldless.IsEmpty then [] else [ enumOf fieldless ]) with
        | [] -> None
        | all -> Some(anyOf all)

/// A record's (or a case's) fields as an object; None if any field has none.
and private fieldsObj ids (fields: Reflection.PropertyInfo array) =
    fields
    |> Array.toList
    |> List.traverseOptionM (fun f -> schemaOf ids f.PropertyType |> Option.map (fun s -> f.Name, s))
    |> Option.map obj

/// The schema for 'T with the given ids, as a JSON string.
let forType<'T> (ids: Ids) =
    match schemaOf ids typeof<'T> with
    | Some s -> s.ToJsonString()
    | None -> failwith $"Schema: {typeof<'T>.Name} has no valid shape with these ids"

/// Case names of a union that survive with these ids (for prompts that list the allowed ops).
let casesWithIds<'T> (ids: Ids) =
    FSharpType.GetUnionCases(typeof<'T>, true)
    |> Array.filter (fun c -> c.GetFields() |> Array.forall (fun f -> (schemaOf ids f.PropertyType).IsSome))
    |> Array.map _.Name
    |> Array.toList
