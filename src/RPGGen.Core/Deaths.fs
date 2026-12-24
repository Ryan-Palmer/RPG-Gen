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

/// Words that can only mean that somebody has died, said of `name` or of a pronoun: "the wolf died" is not hers. Chosen on
/// the pages that #290's readers judged, on the strict side (docs/design/plain-death.md): "lay still", "her life slipping
/// away" and "the light left her eyes" are not here.
let private plainWords (name: string) =
    let named =
        Cues.namingWords name
        |> List.map Regex.Escape
        |> List.append [ Regex.Escape name ]
        |> String.concat "|"

    let who = $"(?:{named}|he|she|they)"
    let whose = $"(?:(?:{named})['’]s?|his|her|their)"

    [ $@"{who} (?:was|were|lay|fell) (?:already |quite |now |truly )?dead"
      $@"{who} (?:had |then |finally )?died"
      $@"{who} (?:was|were) gone(?=[.!,]? *$)"
      $@"{who} no longer (?:breathed|lived)"
      $@"{whose} (?:corpse|dead body|lifeless (?:body|form)|passing)"
      $@"{whose} (?:[\w-]+ ){{0,2}}breath(?:s|ing)?,? (?:[\w-]+ ){{0,3}}(?:ceased|stopped|gone|vanished|forever)"
      $@"{whose} life (?:had |having )?(?:[\w-]+ )?(?:left|departed|fled|slipped away|extinguished|surrendered|flickered out)"
      $@"life (?:had |having )?(?:departed|fled|left|ebbed) (?:from )?(?:{named}|him|her|them)"
      $@"{whose} spirit (?:had )?departed"
      "(?:silence|stillness|quiet) of (?:death|the (?:dead|drowned))" ]
    |> Cues.wholeWords

/// Where one sentence ends and the next begins.
let private betweenSentences = Regex(@"(?<=[.!?…][""”’']?)\s+", RegexOptions.CultureInvariant)

/// Does the page say plainly that this character has died: `plainWords` in a sentence that names them, or in one of
/// the next two ("Mira lay still. Her breathing had ceased.")? Spoken words do not count: a friend may cry it and be wrong.
let isPlain (narration: string) (character: Character) =
    let sentences = Cues.outsideQuotes narration |> betweenSentences.Split |> List.ofArray
    let plain = plainWords character.Name

    let names (sentence: string) = Cues.namesSomeone character.Name (Id.character character.Id) sentence

    "" :: "" :: sentences
    |> List.windowed 3
    |> List.exists (fun near -> plain.IsMatch(List.last near) && List.exists names near)
