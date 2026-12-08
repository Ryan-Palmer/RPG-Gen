/// JSON Schemas for model output, generated from the F# types so they cannot drift from the unions.
/// The shape matches Json.options (external tags, named fields, unwrapped records and fieldless tags).
/// Ids become enums of the ids that exist this turn; a union case that needs an id kind with no ids
/// (UpdateQuest when there are no quests) is left out, because an empty enum can match nothing.
module RPGGen.Engine.Schema

open System
open System.Collections.Generic
open System.Text.Json.Nodes
open Microsoft.FSharp.Reflection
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

exception private NoIds

let private obj (props: (string * JsonNode) list) =
    let o = JsonObject()
    o["type"] <- JsonValue.Create "object"
    let p = JsonObject()

    for name, s in props do
        p[name] <- s

    o["properties"] <- p
    o["required"] <- JsonArray(props |> List.map (fun (n, _) -> JsonValue.Create n :> JsonNode) |> List.toArray)
    o["additionalProperties"] <- JsonValue.Create false
    o :> JsonNode

let private typ (t: string) = JsonObject(dict [ "type", JsonValue.Create t :> JsonNode ]) :> JsonNode

let private enumOf (values: string list) =
    let o = JsonObject()
    o["type"] <- JsonValue.Create "string"
    o["enum"] <- JsonArray(values |> List.map (fun v -> JsonValue.Create v :> JsonNode) |> List.toArray)
    o :> JsonNode

let private anyOf (schemas: JsonNode list) =
    match schemas with
    | [ one ] -> one
    | many ->
        let o = JsonObject()
        o["anyOf"] <- JsonArray(List.toArray many)
        o :> JsonNode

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

let rec private schemaOf (ids: Ids) (t: Type) : JsonNode =
    match idEnum ids t with
    | Some [] -> raise NoIds
    | Some values -> enumOf values
    | None ->
        if t = typeof<string> then typ "string"
        elif t = typeof<int> || t = typeof<int64> || t = typeof<uint64> then typ "integer"
        elif t = typeof<bool> then typ "boolean"
        elif t = typeof<float> || t = typeof<float32> || t = typeof<decimal> then typ "number"
        elif isOption t then
            anyOf [ schemaOf ids (t.GetGenericArguments()[0]); typ "null" ]
        elif isList t then
            let item =
                match (if t.IsArray then t.GetElementType() else t.GetGenericArguments()[0]) with
                | null -> failwith $"Schema: no element type for {t.FullName}"
                | e -> e

            let o = JsonObject()
            o["type"] <- JsonValue.Create "array"
            o["items"] <- schemaOf ids item
            // Grammar-enforced cap: Gemma can fall into repeating one op until the output is cut off
            // (DECISIONS 8 Dec). Real pages never needed more than 10.
            o["maxItems"] <- JsonValue.Create maxItems
            o :> JsonNode
        elif FSharpType.IsRecord(t, true) then
            FSharpType.GetRecordFields(t, true)
            |> Array.map (fun p -> p.Name, schemaOf ids p.PropertyType)
            |> Array.toList
            |> obj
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
        let fieldless = cases |> Array.filter (fun c -> c.GetFields().Length = 0) |> Array.map _.Name

        let withFields =
            cases
            |> Array.filter (fun c -> c.GetFields().Length > 0)
            |> Array.choose (fun c ->
                try
                    let fields = c.GetFields()

                    let body =
                        if fields.Length = 1 && FSharpType.IsRecord(fields[0].PropertyType, true) then
                            schemaOf ids fields[0].PropertyType
                        else
                            fields |> Array.map (fun f -> f.Name, schemaOf ids f.PropertyType) |> Array.toList |> obj

                    Some(obj [ c.Name, body ])
                with NoIds ->
                    None)
            |> Array.toList

        // Cases with fields first: the model leans toward whatever is listed first, and the fieldless ones
        // (NoRoll) are the lazy choice.
        let all = withFields @ (if fieldless.Length > 0 then [ enumOf (List.ofArray fieldless) ] else [])

        if all.IsEmpty then raise NoIds else anyOf all

/// The schema for 'T with the given ids, as a JSON string.
let forType<'T> (ids: Ids) =
    (schemaOf ids typeof<'T>).ToJsonString()

/// Case names of a union that survive with these ids (for prompts that list the allowed ops).
let casesWithIds<'T> (ids: Ids) =
    FSharpType.GetUnionCases(typeof<'T>, true)
    |> Array.filter (fun c ->
        try
            c.GetFields() |> Array.iter (fun f -> schemaOf ids f.PropertyType |> ignore)
            true
        with NoIds ->
            false)
    |> Array.map _.Name
    |> Array.toList
