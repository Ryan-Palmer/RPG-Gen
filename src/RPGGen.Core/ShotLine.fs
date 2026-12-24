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

/// One person in the picture, and what they do. Empty: the page does not say.
type Figure = { Who: CharacterId; Does: string }

/// The picture's act, written before whose it is: with the name first, the model gave one person's fall to another.
type Deed = { Does: string; Who: CharacterId }

/// The model's answer. Field order is the writing order: the act first, always someone's, then who else shows, then how near.
type Draft =
    { Act: Deed
      Others: Figure list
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

/// The answer's own word for a distance, written after what someone does ("doubles over, WholeBodies"): never the page's.
let private strayDistance =
    let words = distances |> List.map string |> String.concat "|"
    Regex $@"[\s,;(]*\b({words})\b[).]*$"

/// "Mira kneels ..." from what the model wrote of her: with her name or a pronoun in front, or neither.
let private figureLine (name: string) (does: string) =
    let does = strayDistance.Replace(oneLine does, "")
    let start = Regex.Match(does, @"^(she|he|they|it)\s+", RegexOptions.IgnoreCase)
    let does = does.Substring start.Length

    if does = "" then name + "."
    elif does.StartsWith(name, StringComparison.OrdinalIgnoreCase) then sentence does
    else sentence $"{name} {Char.ToLowerInvariant does[0]}{does[1..]}"

/// The page's shot. `people`: those the players can see on the page, the only ones a line may hold; someone named twice is
/// kept once, where the act is. Error when the answer gives no act.
let shot (people: Character list) (draft: Draft) : Result<Shot, string> =
    // The model sometimes writes an id for a name: "drifts to bram's side".
    let withNames (text: string) =
        (text, people)
        ||> List.fold (fun text person ->
            if Id.character person.Id = person.Name.ToLowerInvariant() then
                Regex.Replace(text, $@"\b{Regex.Escape(Id.character person.Id)}\b", person.Name)
            else
                text)

    let lineOf who does =
        people
        |> List.tryFind (fun person -> person.Id = who)
        |> Option.map (fun person -> figureLine person.Name (withNames does))

    match lineOf draft.Act.Who draft.Act.Does with
    | None -> Error "the shot line's act is nobody's here"
    | Some _ when String.IsNullOrWhiteSpace draft.Act.Does -> Error "the shot line gives no act"
    | Some act ->
        let others =
            draft.Others
            |> List.distinctBy _.Who
            |> List.filter (fun figure -> figure.Who <> draft.Act.Who)
            |> List.choose (fun figure -> lineOf figure.Who figure.Does)
            |> List.truncate (maxPeople - 1)

        Ok
            { Shot = opening draft.Distance + String.concat " " (act :: others)
              Mood = oneLine draft.Mood }
