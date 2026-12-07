module RPGGen.Engine.Json

open System.Text.Json
open System.Text.Json.Serialization

/// One JSON shape for the log, the API and model output:
///   unions are { "Case": { "field": ... } }, fieldless cases are plain strings ("Strength"),
///   a case holding one record is { "Case": { ...record } }, single-case id unions are plain strings,
///   None is left out when writing, and a missing or null field reads as None, so new option fields never
///   break old logs (model output writes null; that reads as None too).
let fsharpOptions =
    JsonFSharpOptions
        .Default()
        .WithUnionExternalTag()
        .WithUnionNamedFields()
        .WithUnionUnwrapRecordCases()
        .WithUnionUnwrapFieldlessTags()
        .WithSkippableOptionFields(SkippableOptionFields.Always, deserializeNullAsNone = true)

let options =
    let o = fsharpOptions.ToJsonSerializerOptions()
    o.WriteIndented <- false
    o

let serialize (value: 'T) = JsonSerializer.Serialize<'T>(value, options)

let deserialize<'T> (json: string) : Result<'T, string> =
    try
        match JsonSerializer.Deserialize(json, typeof<'T>, options) with
        | null -> Error "null"
        | v -> Ok(v :?> 'T)
    with e ->
        Error e.Message
