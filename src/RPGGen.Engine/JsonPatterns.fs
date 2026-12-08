/// Active patterns for reading JSON we did not write (LM Studio replies, eval outcomes): a property by name, and
/// the kind of a value. Opened with the RPGGen.Engine namespace.
[<AutoOpen>]
module RPGGen.Engine.JsonPatterns

open System.Text.Json

/// The value is a JSON object.
let (|ObjectValue|_|) (element: JsonElement) = element.ValueKind = JsonValueKind.Object

/// The value is a JSON array.
let (|ArrayValue|_|) (element: JsonElement) = element.ValueKind = JsonValueKind.Array

/// An object's property by name (None for a missing property, or when the value is not an object).
[<return: Struct>]
let (|Prop|_|) (name: string) (element: JsonElement) =
    match element.ValueKind with
    | JsonValueKind.Object ->
        match element.TryGetProperty name with
        | true, value -> ValueSome value
        | _ -> ValueNone
    | _ -> ValueNone
