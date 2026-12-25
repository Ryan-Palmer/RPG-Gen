/// The deaths of party members, told by code (#290, docs/design/untold-deaths.md): a page's last dice fall after its beat and
/// summary are written, so what the model wrote may still have a member who died on the page alive.
module RPGGen.Core.Deaths

open System.Text.RegularExpressions

/// The party members who died between the world `before` a page and the world `after` it, in party order.
let between (before: World) (after: World) : Character list =
    let dead (world: World) id = world.Characters.TryFind id |> Option.filter (fun character -> character.Life = Dead)

    after.Party |> List.choose (fun id -> if (dead before id).IsSome then None else dead after id)

/// `text` with one plain sentence after it for each of `died`; `text` itself when nobody died.
let toldAfter (died: Character list) (text: string) =
    let sentences = died |> List.map (fun character -> $"{character.Name} is dead.")

    String.concat " " ((if text = "" then [] else [ text ]) @ sentences)

/// The party members dead at the end of `pages`, in party order, each with the page they died on.
let ofPages (pages: Page list) : (Character * int) list =
    let world = Evolve.ofPages pages

    [ for character in world.Party |> List.choose world.Characters.TryFind do
          if character.Life = Dead then
              match
                  pages
                  |> List.tryFindBack (fun page -> page.Events |> List.contains (LifeChanged(character.Id, Dead)))
              with
              | Some page -> character, page.Number
              | None -> () ]

/// Words that can only mean that somebody has died, said of the character's name or pronoun: "the wolf died"
/// is not hers. Chosen on the pages that #290's readers judged, on the strict side (docs/design/plain-death.md): "lay still", "her breath
/// vanished", "her life slipping away" and "the light left her eyes" are not here.
let private plainWords (character: Character) =
    let named =
        Cues.namingWords character.Name
        |> List.map Regex.Escape
        |> List.append [ Regex.Escape character.Name ]
        |> String.concat "|"

    // Their own pronouns, if known: "he was dead" is somebody else on a page where she dies (#479).
    let they, their, them =
        match character.Pronouns with
        | Some Pronouns.She -> "she", "her", "her"
        | Some Pronouns.He -> "he", "his", "him"
        | Some Pronouns.They -> "they", "their", "them"
        | Some Pronouns.It -> "it", "its", "it"
        | None -> "he|she|they", "his|her|their", "him|her|them"

    let who = $"(?:{named}|{they})"
    let whose = $"(?:(?:{named})['’]s?|{their})"

    [ $@"{who} (?:was|were|lay|fell) (?:already |quite |now |truly )?dead"
      $@"{who} (?:had |then |finally )?died"
      $@"{who} (?:was|were) gone(?=[.!,]? *$)"
      $@"{who} no longer (?:breathed|lived)"
      $@"{whose} (?:corpse|dead body|lifeless (?:body|form)|passing)"
      $@"{whose} (?:[\w-]+ ){{0,2}}breath(?:s|ing)?,? (?:[\w-]+ ){{0,3}}(?:ceased|stopped|forever)"
      $@"{whose} life (?:had |having )?(?:[\w-]+ )?(?:left|departed|fled|slipped away|extinguished|surrendered|flickered out)"
      $@"life (?:had |having )?(?:departed|fled|left|ebbed) (?:from )?(?:{named}|{them})"
      $@"{whose} spirit (?:had )?departed"
      "(?:silence|stillness|quiet) of (?:death|the (?:dead|drowned))" ]
    |> Cues.wholeWords

/// Where one sentence ends and the next begins.
let private betweenSentences = Regex(@"(?<=[.!?…][""”’']?)\s+", RegexOptions.CultureInvariant)

/// Does the page say plainly that this character has died: `plainWords` in a sentence that names them, or in one of
/// the next two ("Mira lay still. Her breathing had ceased.")? Spoken words do not count: a friend may cry it and be wrong.
let isPlain (narration: string) (character: Character) =
    let sentences = Cues.outsideQuotes narration |> betweenSentences.Split |> List.ofArray
    let plain = plainWords character

    let names (sentence: string) = Cues.namesSomeone character.Name (Id.character character.Id) sentence

    "" :: "" :: sentences
    |> List.windowed 3
    |> List.exists (fun near -> plain.IsMatch(List.last near) && List.exists names near)

/// How code tells it on the page itself, in the storyteller's tense. None points back at the page ("that", "there") nor
/// speaks of breath or blood: its last words may be about somebody else, or tell of the death otherwise.
let private tellings: (string -> bool -> string) list =
    [ fun names _ -> $"{names} did not live through it."
      fun names isOne -> $"""{names} {if isOne then "was" else "were"} dead."""
      fun names _ -> $"{names} had died."
      fun names _ -> $"Death had taken {names}."
      fun names _ -> $"{names} had not survived."
      fun names _ -> $"There was no life left in {names}." ]

/// The sentence code adds under a page's narration (#296) for those of `died` whom the page does not plainly say have died;
/// None when it says so of each. `seed`: the story's, for where to begin; `earlier`: the story so far. Each page with a
/// death takes the next telling, so no two of the first six in a story read the same.
let lastWord (seed: uint64) (earlier: Page list) (died: Character list) (narration: string) : string option =
    match died |> List.filter (isPlain narration >> not) |> List.map _.Name with
    | [] -> None
    | untold ->
        let before = ofPages earlier |> List.map snd |> List.distinct |> List.length

        let names =
            match List.rev untold with
            | last :: (_ :: _ as others) -> String.concat ", " (List.rev others) + $" and {last}"
            | _ -> untold.Head

        let telling = tellings[(int (seed % uint64 tellings.Length) + before) % tellings.Length]
        Some(telling names untold.Tail.IsEmpty)
