/// Lines of a story that another build wrote, with something in them that this one does not know: an event, a field's value or a
/// roll that a later build took out, or a newer one brought. A story must always open, so what is not known is stepped over and
/// the rest is read. It is left out of what is read only: the file is never written from it (Store).
/// The line's own types say what may go: an element of a list, an entry of a map, the value of a field that may be missing.
module RPGGen.Engine.OtherBuilds

open System
open System.Text.Json
open FSharp.Reflection
open RPGGen.Core

/// JSON that reads, and the names of what was left out of it: never its words, which are the story's.
type private Kept = { Json: string; LeftOut: string list }

// Private types too: Store reads a line's number alone as one.
let private isRecord (kind: Type) = FSharpType.IsRecord(kind, true)
let private isUnion (kind: Type) = FSharpType.IsUnion(kind, true)
let private fieldsOf (kind: Type) = FSharpType.GetRecordFields(kind, true)
let private casesOf (kind: Type) = FSharpType.GetUnionCases(kind, true)

let private isOf (definition: Type) (kind: Type) = kind.IsGenericType && kind.GetGenericTypeDefinition() = definition

let private isList (kind: Type) = isOf typedefof<int list> kind || isOf typedefof<Set<int>> kind
let private isMap = isOf typedefof<Map<int, int>>
let private isOption = isOf typedefof<int option>

let private reads (kind: Type) (json: string) =
    try
        JsonSerializer.Deserialize(json, kind, Json.options) |> isNull |> not || isOption kind
    with _ ->
        false

let private isName (text: string) = text.Length <= 40 && text |> Seq.forall Char.IsAsciiLetterOrDigit

/// What an element of a list is called: its case, when it has one.
let private called (kind: Type) (element: JsonElement) =
    let case =
        match element.ValueKind with
        | _ when not (isUnion kind) -> None
        | JsonValueKind.Object -> element.EnumerateObject() |> Seq.tryHead |> Option.map _.Name
        | JsonValueKind.String -> Option.ofObj (element.GetString())
        | _ -> None

    case |> Option.filter isName |> Option.defaultValue kind.Name

/// What stands for a field that is missing or holds nothing that reads. An event without one of its own words or numbers says
/// something else, so it goes as a whole; a page stays a page while its number and its words are there.
let private emptyOf (owner: Type) (field: Reflection.PropertyInfo) =
    match field.PropertyType with
    | kind when isOption kind -> Some "null"
    | kind when isList kind -> Some "[]"
    | kind when isMap kind -> Some "{}"
    | _ when owner <> typeof<Page> || field.Name = "Narration" -> None
    | kind when kind = typeof<string> -> Some "\"\""
    | kind when kind = typeof<bool> -> Some "false"
    | _ -> None

let private quoted (name: string) = JsonSerializer.Serialize name

let private asObject (entries: (string * string) list) =
    entries
    |> List.map (fun (name, json) -> $"{quoted name}:{json}")
    |> String.concat ","
    |> fun entries -> "{" + entries + "}"

/// As much of `element` as reads as a `kind`; None when nothing of it can stand.
let rec private keep (kind: Type) (element: JsonElement) : Kept option =
    let json = element.GetRawText()

    if reads kind json then
        Some { Json = json; LeftOut = [] }
    else
        match element.ValueKind with
        | JsonValueKind.Null -> None
        | _ when isOption kind -> keep (kind.GetGenericArguments()[0]) element
        | JsonValueKind.Array when isList kind ->
            let inner = kind.GetGenericArguments()[0]

            let elements =
                element.EnumerateArray() |> Seq.map (fun element -> element, keep inner element) |> Seq.toList

            Some
                { Json = "[" + (elements |> List.choose (snd >> Option.map _.Json) |> String.concat ",") + "]"
                  LeftOut =
                    elements
                    |> List.collect (fun (element, kept) ->
                        match kept with
                        | Some kept -> kept.LeftOut |> List.map (fun part -> $"{called inner element} {part}")
                        | None -> [ called inner element ]) }
        // A map whose keys are not text: pairs of a key and a value.
        | JsonValueKind.Array when isMap kind ->
            let key = kind.GetGenericArguments()[0]
            let inner = kind.GetGenericArguments()[1]

            let pairs =
                element.EnumerateArray()
                |> Seq.map (fun pair ->
                    match pair.ValueKind with
                    | JsonValueKind.Array when pair.GetArrayLength() = 2 ->
                        keep inner pair[1]
                        |> Option.map (fun kept ->
                            { kept with
                                Json = $"[{pair[0].GetRawText()},{kept.Json}]" })
                        // Its key is one that this build knows.
                        |> Option.filter (fun kept -> reads kind $"[{kept.Json}]")
                    | _ -> None)
                |> Seq.toList

            Some
                { Json = "[" + (pairs |> List.choose (Option.map _.Json) |> String.concat ",") + "]"
                  LeftOut = pairs |> List.collect (Option.map _.LeftOut >> Option.defaultValue [ key.Name ]) }
        | JsonValueKind.Object when isMap kind ->
            let inner = kind.GetGenericArguments()[1]

            let entries =
                element.EnumerateObject()
                |> Seq.map (fun entry ->
                    let isKey = reads kind (asObject [ entry.Name, entry.Value.GetRawText() ])

                    entry.Name,
                    keep inner entry.Value
                    // A value that reads under a name that does not.
                    |> Option.filter (fun kept -> isKey || reads kind (asObject [ entry.Name, kept.Json ])))
                |> Seq.toList

            Some
                { Json =
                    entries
                    |> List.choose (fun (name, kept) -> kept |> Option.map (fun kept -> name, kept.Json))
                    |> asObject
                  LeftOut =
                    entries
                    |> List.collect (fun (_, kept) ->
                        kept |> Option.map _.LeftOut |> Option.defaultValue [ inner.Name ]) }
        | JsonValueKind.Object when isRecord kind -> keepFields kind (fieldsOf kind |> Array.toList) element
        | JsonValueKind.Object when isUnion kind ->
            element.EnumerateObject()
            |> Seq.tryExactlyOne
            |> Option.bind (fun entry ->
                casesOf kind
                |> Array.tryFind (fun case -> case.Name = entry.Name)
                |> Option.map (fun case -> entry, List.ofArray (case.GetFields())))
            |> Option.bind (fun (entry, fields) ->
                match fields with
                // Written as the record itself (Json.options).
                | [ only ] when isRecord only.PropertyType -> keep only.PropertyType entry.Value
                | _ when entry.Value.ValueKind = JsonValueKind.Object -> keepFields kind fields entry.Value
                | _ -> None
                |> Option.map (fun kept ->
                    { kept with
                        Json = asObject [ entry.Name, kept.Json ] }))
            |> Option.filter (fun kept -> reads kind kept.Json)
        | _ -> None

/// The object with each of `fields` as far as it reads. None when one that must be there does not.
and private keepFields (owner: Type) (fields: Reflection.PropertyInfo list) (element: JsonElement) : Kept option =
    let given = element.EnumerateObject() |> Seq.map (fun entry -> entry.Name, entry.Value) |> Map.ofSeq

    let kept =
        fields
        |> List.map (fun field ->
            let nothing leftOut = emptyOf owner field |> Option.map (fun json -> { Json = json; LeftOut = leftOut })

            match given.TryFind field.Name with
            | None -> nothing []
            | Some value ->
                keep field.PropertyType value
                |> Option.map (fun kept ->
                    { kept with
                        LeftOut = kept.LeftOut |> List.map (fun part -> $"{field.Name}: {part}") })
                |> Option.orElseWith (fun () -> nothing [ field.Name ])
            |> Option.map (fun kept -> field.Name, kept))

    if kept |> List.exists _.IsNone then
        None
    else
        let kept = kept |> List.choose id

        Some
            { Json = kept |> List.map (fun (name, kept) -> name, kept.Json) |> asObject
              LeftOut = kept |> List.collect (fun (_, kept) -> kept.LeftOut) }

/// What this build knows of a line that does not read, with the names of what was left out; None when nothing of it can stand.
let read<'T> (line: string) : ('T * string list) option =
    try
        use json = JsonDocument.Parse(CopperLogs.read line)

        keep typeof<'T> json.RootElement
        |> Option.bind (fun kept ->
            Json.deserialize<'T> kept.Json |> Result.toOption |> Option.map (fun value -> value, kept.LeftOut))
    with :? JsonException ->
        None

/// Every name of a field or a case that a line of 'T may hold, those of older money (CopperLogs) too.
let names<'T> () : Set<string> =
    let rec add (seen: Set<string>, names: Set<string>) (kind: Type) =
        if seen.Contains(string kind) then
            seen, names
        else
            let own, inner =
                if kind.IsGenericType && not (isRecord kind) then
                    [], kind.GetGenericArguments() |> Array.toList
                elif isRecord kind then
                    let fields = fieldsOf kind |> Array.toList
                    fields |> List.map _.Name, fields |> List.map _.PropertyType
                elif isUnion kind then
                    let cases = casesOf kind |> Array.toList
                    let fields = cases |> List.collect (fun case -> List.ofArray (case.GetFields()))
                    (cases |> List.map _.Name) @ (fields |> List.map _.Name), fields |> List.map _.PropertyType
                elif FSharpType.IsTuple kind then
                    [], FSharpType.GetTupleElements kind |> Array.toList
                else
                    [], []

            inner |> List.fold add (seen.Add(string kind), names + Set.ofList own)

    add (Set.empty, Set.ofSeq CopperLogs.names.Keys) typeof<'T> |> snd
