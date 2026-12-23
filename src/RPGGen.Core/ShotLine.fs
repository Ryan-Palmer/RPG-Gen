/// The shot line of a page's picture (#371, #372, docs/design/picture-moment.md): the model fills typed fields from the
/// page's finished words, and code joins them into the one line the illustrator, the caption and the cast rule read.
module RPGGen.Core.ShotLine

open System
open System.Text.RegularExpressions

/// How near the picture is seen. Each opens the line in words of its own (`opening`), so a stored line tells it back.
type Distance =
    | CloseUp
    | WaistUp
    | WholeBodies
    | FarOff

/// One person in the picture, and what their body and hands do.
type Figure = { Who: CharacterId; Body: string }

/// The model's answer. Field order is the writing order: the act first, then who shows it, then how near.
type Draft =
    { Moment: string
      People: Figure list
      Distance: Distance
      Mood: string }

/// At most this many people in the line: a picture holds no more (`Illustrate.maxCast`).
let maxPeople = 4

let distances = [ CloseUp; WaistUp; WholeBodies; FarOff ]

let private opening distance =
    match distance with
    | CloseUp -> "A close view of hands or a face: "
    | WaistUp -> "Seen near, from the waist up: "
    | WholeBodies -> "Whole figures: "
    | FarOff -> "Seen from far off, the people small: "

/// How near a stored line is seen; None for a line written before this rule, or by a fallback.
let distanceOf (line: string) =
    distances
    |> List.tryFind (fun distance -> line.StartsWith(opening distance, StringComparison.Ordinal))

/// The distances offered for a page after one whose line was `last`: never the same twice running (#378).
let offered (last: string option) =
    let used = last |> Option.bind distanceOf
    distances |> List.filter (fun distance -> Some distance <> used)

let private oneLine (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

let private sentence (text: string) =
    let text = oneLine text
    if text = "" || ".!?".Contains text[text.Length - 1] then text else text + "."

/// "Mira kneels ..." from what the model wrote of her body: with her name or a pronoun in front, or neither.
let private figureLine (name: string) (body: string) =
    let start = Regex.Match(oneLine body, @"^(she|he|they|it)\s+", RegexOptions.IgnoreCase)
    let body = (oneLine body).Substring start.Length

    if body = "" then name + "."
    elif body.StartsWith(name, StringComparison.OrdinalIgnoreCase) then sentence body
    else sentence $"{name} {Char.ToLowerInvariant body[0]}{body[1..]}"

/// The page's shot. `people`: those the players can see on the page, the only ones a line may hold; someone named twice is
/// kept once. Error when the answer gives no act.
let shot (people: Character list) (draft: Draft) : Result<Shot, string> =
    match sentence draft.Moment with
    | "" -> Error "the shot line gives no act"
    | moment ->
        let figures =
            draft.People
            |> List.distinctBy _.Who
            |> List.choose (fun figure ->
                people
                |> List.tryFind (fun person -> person.Id = figure.Who)
                |> Option.map (fun person -> figureLine person.Name figure.Body))
            |> List.truncate maxPeople

        Ok
            { Shot = opening draft.Distance + String.concat " " (moment :: figures)
              Mood = oneLine draft.Mood }
