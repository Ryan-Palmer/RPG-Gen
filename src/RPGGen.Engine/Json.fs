module RPGGen.Engine.Json

open System.Text.Json
open System.Text.Json.Serialization
open RPGGen.Core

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

/// Reads a check by its one name, as the models write it (#351: "Athletics", "Strength", "SavingThrowDexterity"), or as it
/// is stored, { "SkillCheck": { "skill": "Athletics" } }. Always writes the stored shape.
type private CheckConverter() =
    inherit JsonConverter<CheckKind>()

    let stored = fsharpOptions.ToJsonSerializerOptions()
    let named = Map.ofList Rules.checkNames

    override _.Read(reader, _, _) =
        if reader.TokenType = JsonTokenType.String then
            let name = reader.GetString() |> string

            match named.TryFind name with
            | Some check -> check
            | None -> raise (JsonException $"no check is called '{name}'")
        else
            match JsonSerializer.Deserialize<CheckKind>(&reader, stored) with
            | null -> raise (JsonException "a check is null")
            | check -> check

    override _.Write(writer, check, _) = JsonSerializer.Serialize<CheckKind>(writer, check, stored)

let options =
    let options = fsharpOptions.ToJsonSerializerOptions()
    options.Converters.Insert(0, CheckConverter())
    options

let serialize (value: 'T) = JsonSerializer.Serialize<'T>(value, options)

let deserialize<'T> (json: string) : Result<'T, string> =
    try
        match JsonSerializer.Deserialize(json, typeof<'T>, options) with
        | null -> Error "null"
        | value -> Ok(value :?> 'T)
    with error ->
        Error error.Message
