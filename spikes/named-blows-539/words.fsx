// #539: what a player's line tells of a person, by the words alone. Shared by the count and the hard set.
open System.Text.RegularExpressions
open RPGGen.Core

/// Words that tell nothing of a look. Only for this count; no rule of the game.
let private empty =
    Set.ofList
        [ "with"; "that"; "this"; "from"; "their"; "them"; "they"; "into"; "onto"; "over"; "under"; "have"; "has"; "and"; "the"; "his"
          "her"; "its"; "for"; "are"; "was"; "who"; "but"; "not"; "one"; "two"; "all"; "out"; "off"; "her"; "him"; "she"; "you"; "your"
          "like"; "than"; "when"; "while"; "wants"; "keeps"; "made"; "very"; "about"; "around"; "through"; "between"; "against"; "where" ]

let private bare (word: string) = if word.Length > 4 && word.EndsWith 's' && not (word.EndsWith "ss") then word[.. word.Length - 2] else word

let private wordsOf (text: string) =
    Regex.Matches(text.ToLowerInvariant(), "[a-z]+")
    |> Seq.map (fun one -> one.Value)
    |> Seq.filter (fun word -> word.Length >= 3 && not (empty.Contains word))
    |> Seq.map bare
    |> Set.ofSeq

/// The line names this person as the guard reads the act today: a word of the name, in any case.
let names (input: string) (person: Character) = Cues.namesSomeone person.Name (Id.character person.Id) input

/// The words of this person's look (what they are, how they look) that the line has.
let look (input: string) (person: Character) =
    Set.intersect (wordsOf input) (wordsOf $"{person.Concept} {person.Visual} {person.Description}")

/// Every word of the line that tells of this person: of the name or the look.
let told (input: string) (person: Character) = Set.union (look input person) (Set.intersect (wordsOf input) (wordsOf person.Name))

/// The stricter reading of the name (#477): the whole name in any case, or a naming word written as the name writes it.
let gives (input: string) (person: Character) =
    let has options (words: string) = Regex.IsMatch(input, Cues.boundedPattern "A-Za-z0-9" words, options)

    has RegexOptions.IgnoreCase (Regex.Replace(person.Name, @"^(the|an?)\s+", "", RegexOptions.IgnoreCase))
    || Cues.namingWords person.Name |> List.exists (fun word -> has RegexOptions.None word || has RegexOptions.None (word + "s") || has RegexOptions.None (bare word))

/// The same with no list of empty words: every word of four letters or more.
let toldPlain (input: string) (person: Character) =
    let wordsOf (text: string) =
        Regex.Matches(text.ToLowerInvariant(), "[a-z]+") |> Seq.map (fun one -> one.Value) |> Seq.filter (fun word -> word.Length >= 4) |> Seq.map bare |> Set.ofSeq

    Set.intersect (wordsOf input) (wordsOf $"{person.Name} {person.Concept} {person.Visual} {person.Description}")

/// Everything that `tells` this person in the line tells somebody else of `others` too; false when it tells nothing of them.
let alike tells (input: string) (who: Character) (others: Character list) =
    let told: Set<string> = tells input who
    not told.IsEmpty && others |> List.exists (fun one -> Set.isSubset told (tells input one))
