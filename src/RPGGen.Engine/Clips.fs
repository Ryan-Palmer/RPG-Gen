/// The voice of each person outside the party (#46, docs/design/npc-voices.md): one clip, designed once from their look
/// and frozen in the story folder, which every later line is cloned from. Pure: paths and words, never files.
module RPGGen.Engine.Clips

open RPGGen.Core

/// What every designed clip says: about eight seconds of plain talk, in nobody's words.
/// Never change it: every clip in a saved story says it, and is cloned with it.
let words =
    "Well now, you have come a long way to find me, and the road is no kinder than it was. Sit down, then, and tell me what you want."

/// What a reader reads aloud to record a voice (#655): a little under thirty seconds, the most that the voice is meant to be given: calm, asking, excited and quiet, for the copy has
/// only the moods it was given. It may be changed: each recording that is kept has its own words beside it (`saidIn`).
let script =
    "Come in out of the rain, and take the chair by the fire. Have you heard what they found under the old mill? A door, a great stone door, and nobody has ever seen it open! I went down there myself last night. I put my ear against it, very quietly, and something on the other side said my name. Well, I ran. Of course I did, I'm not a fool. But I can't stop thinking about it. So here is my plan. You bring the lantern, I'll bring the bread and cheese, and tomorrow, at first light, we knock."

/// The file of a recording's words, beside the recording.
let wordsFile (clip: string) = System.IO.Path.ChangeExtension(clip, ".txt")

let folder = "clips"

/// Where a person's clip lives in the story folder. People of one name and the same pronouns share it ("Gondolier",
/// "Gondolier 2"; #345), as they are one person to the speaker question (`Speakers.talkers`). The name alone for someone
/// with no pronouns: a log before #311, whose clips keep their place.
let path (person: Character) =
    let name =
        match (Names.nameKey person.Name).Replace(' ', '-').Replace("'", "") with
        | "" -> Id.character person.Id
        | key -> key

    let which = person.Pronouns |> Option.map (Pronouns.subject >> (+) "-") |> Option.defaultValue ""
    $"{folder}/{name}{which}.wav"

/// Who a voice belongs to, said before the look, which rarely says it and never for "they" (#311): a woman, a boy, a person
/// (`Portraits.personNoun`, as in pictures; #345), or only the voice's kind for someone who may be no person, or several.
/// Nothing for an "it": the look says what it is. In a log before #311, by what the page says (`sounds`, Speakers.sounds).
let private speaker (sounds: Pronouns option) (person: Character) =
    let pronouns = person.Pronouns |> Option.orElse sounds

    match pronouns, Portraits.personNoun { person with Pronouns = pronouns } with
    | (None | Some Pronouns.It), _ -> None
    | Some Pronouns.They, Some noun -> Some $"A {noun} with an androgynous voice"
    | Some _, Some noun -> Some $"A {noun}"
    | Some Pronouns.She, None -> Some "A female voice"
    | Some Pronouns.He, None -> Some "A male voice"
    | Some Pronouns.They, None -> Some "An androgynous voice"

/// What a voice is designed from when words of its own say how it sounds (#654): who speaks (`speaker`), then those words.
let sounding (person: Character) (words: string) =
    (speaker None person |> Option.toList) @ [ words ] |> String.concat ", "

/// What a person's voice is designed from: who speaks (`speaker`), then their look. Never the name (no voice is to sound
/// like a real person) nor the concept (for an arc-made person it is their secret role), but for a child or a grown-up
/// when the look does not say (`Portraits.personNoun`). None while they have no look, still wear the plain one (#243) or have only their name for one
/// (an arc's creature, #258): the narrator speaks for them, since a frozen voice made from it would fit nobody.
let description (sounds: Pronouns option) (person: Character) : string option =
    let look = person.Visual.Replace("(", "").Replace(")", "").Trim()

    if look = "" || look = PlayersView.publicLook || person.Visual = person.Name then
        None
    else
        speaker sounds person |> Option.toList |> (fun who -> who @ [ look ]) |> String.concat ", " |> Some

/// Every clip the people of these pages may have, made or not: what a fork copies and a tear-out keeps. None for someone
/// with no look to make one from (`description`): any clip of theirs came from a look on a page these do not have.
let allPaths (pages: Page list) : Set<string> =
    (Evolve.ofPages pages).Characters.Values
    |> Seq.filter (description None >> Option.isSome)
    |> Seq.map path
    |> Set.ofSeq

/// Every clip `events` may have made, each with the looks it may be of: more than one when its people changed, or when
/// two of one name share it.
let private looksOf (events: Event list) : Map<string, Set<string>> =
    events
    |> List.scan (fun world event -> Evolve.fold world [ event ]) Evolve.empty
    |> List.collect (fun world -> List.ofSeq world.Characters.Values)
    |> List.choose (fun person -> description None person |> Option.map (fun look -> path person, look))
    |> List.groupBy fst
    |> List.map (fun (path, found) -> path, found |> List.map snd |> Set.ofList)
    |> Map.ofList

/// The clips a sequel keeps (#223): of each person its page 0 makes who still has the one look their clip was made from.
let carried (earlier: Page list) (setup: Event list) : Set<string> =
    let before = earlier |> List.collect Evolve.pageEvents |> looksOf

    looksOf setup
    |> Map.filter (fun path looks -> looks.Count = 1 && before.TryFind path = Some looks)
    |> Map.keys
    |> Set.ofSeq
