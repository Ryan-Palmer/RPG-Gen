/// Active patterns for reading JSON we did not write (LM Studio replies, eval outcomes): a property by name, and
/// the kind of a value. Opened with the RPGGen.Engine namespace.
[<AutoOpen>]
module RPGGen.Engine.JsonPatterns

open System.Text.Json

/// The value is a JSON object.
let (|ObjectValue|_|) (e: JsonElement) = e.ValueKind = JsonValueKind.Object

/// The value is a JSON array.
let (|ArrayValue|_|) (e: JsonElement) = e.ValueKind = JsonValueKind.Array

/// An object's property by name (None for a missing property, or when the value is not an object).
[<return: Struct>]
let (|Prop|_|) (name: string) (e: JsonElement) =
    match e.ValueKind with
    | JsonValueKind.Object ->
        match e.TryGetProperty name with
        | true, v -> ValueSome v
        | _ -> ValueNone
    | _ -> ValueNone
