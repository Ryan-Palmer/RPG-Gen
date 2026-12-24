module RPGGen.Engine.Json

open System.Text.Json
open System.Text.Json.Serialization

/// One JSON shape for the log, the API and model output:
///   unions are { "Case": { "field": ... } }, fieldless cases are plain strings ("Strength"),
///   a case holding one record is { "Case": { ...record } }, single-case id unions are plain strings,
///   None is left out when writing, and a missing or null field reads as None, so new option fields never
///   break old logs (model output writes null; that reads as None too).
let private fsharpOptions =
    JsonFSharpOptions
        .Default()
        .WithUnionExternalTag()
        .WithUnionNamedFields()
        .WithUnionUnwrapRecordCases()
        .WithUnionUnwrapFieldlessTags()
        .WithSkippableOptionFields(SkippableOptionFields.Always, deserializeNullAsNone = true)

let options = fsharpOptions.ToJsonSerializerOptions()

let serialize (value: 'T) = JsonSerializer.Serialize<'T>(value, options)

/// Reads JSON of any age: amounts in copper, from before #329, come out in gold (`CopperLogs`).
let deserialize<'T> (json: string) : Result<'T, string> =
    try
        match JsonSerializer.Deserialize(CopperLogs.read json, typeof<'T>, options) with
        | null -> Error "null"
        | value -> Ok(value :?> 'T)
    with error ->
        Error error.Message
