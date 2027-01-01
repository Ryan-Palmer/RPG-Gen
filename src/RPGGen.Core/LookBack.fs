/// What the players read on a page long past, found again for a question to the DM (docs/design/looks-back.md). Only the told
/// pages are searched, never the log or the notebook, so nothing hidden can come of it.
module RPGGen.Core.LookBack

open System

/// An older page as the DM is sent it: its number and whole paragraphs of it, word for word.
type Passage = { Page: int; Words: string }

/// At most so many pages, and of a page whole paragraphs up to so many letters (the best one whatever its length).
let mostPages = 3

let private mostLetters = 1200

/// Words of a question that say nothing of what it is about.
let private askingWords =
    "about again already also and any anybody anyone anything are ask asked back been before being both but call called can come \
     could did does done else end even ever every exactly find first for found from gave get give goes gone got had happen \
     happened has have her here hers him his how into its just know last let like long look made make many may mean meant \
     might more most much must name need never nobody not nothing now off old once one only other our ours out over own place \
     please put really remember said same saw say says see seen shall she should show shown since some somebody someone \
     something start still such take tell than that the their them then there these they thing things think this those time \
     told too took two under until upon use used very want was way well went were what when where which while who whom whose \
     why will with would yes yet you your"
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
    |> Set.ofArray

let private endings = [ "ing"; "ed"; "en"; "es"; "s"; "e" ]

/// A word without its ending: carving, carved and carves are one, and so are stopped and stop.
let private stem (word: string) =
    let bare = if word.EndsWith "'s" then word[.. word.Length - 3] else word.Trim '\''

    let cut =
        if bare.Length > 4 && bare.EndsWith "ies" then
            bare[.. bare.Length - 4] + "y"
        else
            endings
            |> List.tryFind (fun ending -> bare.EndsWith ending && bare.Length - ending.Length >= 3)
            |> Option.map (fun ending -> bare[.. bare.Length - ending.Length - 1])
            |> Option.defaultValue bare

    let last = cut.Length - 1

    if last > 2 && cut[last] = cut[last - 1] && not ("sl".Contains cut[last]) then
        cut[.. last - 1]
    else
        cut

/// The telling words of a text by their stems, and the pairs that stand side by side ("iron bolt"), each as often as it is there.
let private stems (text: string) =
    Text.words (text.Replace('’', '\''))
    |> Seq.map (fun word -> if word.Length > 2 && not (askingWords.Contains word) then Some(stem word) else None)
    |> Seq.toList
    |> fun words ->
        List.choose id words
        @ (List.pairwise words
           |> List.choose (function
               | Some first, Some second -> Some $"{first} {second}"
               | _ -> None))
    |> List.countBy id
    |> Map.ofSeq

let private paragraphs (text: string) =
    text.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries ||| StringSplitOptions.TrimEntries)
    |> List.ofArray

/// How much a text has of the question: the weight of each word that it holds, a little more for a word that it says again.
let private worth (weights: Map<string, float>) (words: Map<string, int>) =
    weights
    |> Map.toSeq
    |> Seq.sumBy (fun (word, weight) ->
        match words.TryFind word with
        | Some times -> weight * (1.0 + 0.25 * float (min 3 times - 1))
        | None -> 0.0)

/// Whole paragraphs of a page, the best first until the letters are full, in the page's own order.
let private best weights (narration: string) =
    paragraphs narration
    |> List.indexed
    |> List.sortByDescending (fun (_, text) -> worth weights (stems text))
    |> List.fold
        (fun (kept, letters) (index, text: string) ->
            if List.isEmpty kept || letters + text.Length <= mostLetters then
                (index, text) :: kept, letters + text.Length
            else
                kept, letters)
        ([], 0)
    |> fst
    |> List.sortBy fst
    |> List.map snd
    |> String.concat "\n"

/// A page is sent when what it has of the question is as rare as something that one page in eight has: by one rare word, or by
/// some that are less so. None for "where are we now?".
let private leastWorth = log 8.0

/// The pages that tell most of what the question asks about, the latest page apart (the DM has it whole), the older first. A word
/// that few pages have counts for more.
let passages (pages: Page list) (question: string) : Passage list =
    let older =
        pages
        |> List.take (max 0 (pages.Length - 1))
        |> List.filter (fun page -> not (String.IsNullOrWhiteSpace page.Narration))
        |> List.map (fun page -> page, stems page.Narration)

    let weights =
        stems question
        |> Map.toList
        |> List.map (fun (word, _) ->
            word, older |> List.filter (fun (_, words) -> words.ContainsKey word) |> List.length)
        |> List.filter (fun (_, count) -> count > 0)
        |> List.map (fun (word, count) -> word, log (float (max 16 older.Length) / float count))
        |> Map.ofList

    let found =
        older
        |> List.map (fun (page, words) -> page, worth weights words)
        |> List.filter (fun (_, score) -> score >= leastWorth)
        |> List.sortByDescending snd

    match found with
    | [] -> []
    | (_, most) :: _ ->
        found
        |> List.takeWhile (fun (_, score) -> score >= 0.6 * most)
        |> List.truncate mostPages
        |> List.sortBy (fun (page, _) -> page.Number)
        |> List.map (fun (page, _) ->
            { Page = page.Number
              Words = best weights page.Narration })
