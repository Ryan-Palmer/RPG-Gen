/// Lines that the player puts to somebody ("asks the fishwife") who is nobody in the log when the page ends: whom they are
/// put to, whether the page has them, and when somebody like them is made. No model.
/// `dotnet fsi spikes/spoken-to/count.fsx <out.tsv> <folder>...`: every pages.jsonl below the folders. The rows are for a person to read.
#load "../told-dead-563/count-read.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open ``Count-read``

let arguments = fsi.CommandLineArgs |> List.ofArray |> List.tail
let files = [| for folder in arguments.Tail do yield! Directory.GetFiles(folder, "pages.jsonl", SearchOption.AllDirectories) |]

let options = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
/// As `Addressed` has them.
let talk =
    Regex(@"\b(?:asks?|tells?|thanks?|greets?|begs?|warns?|questions?|bribes?|offers?|pays?|threatens?|confronts?|(?:speaks?|talks?|calls?(?: out)?|shouts?|says?|whispers?|turns?|nods?|explains?)\s+(?:to|with|at))\s+(?=(?<who>[^,.;:!?""“”\r\n]{0,60}))", options)
let rest =
    Regex(@"(?:^|\s)(?:who|whom|whose|what|which|where|when|while|why|how|whether|if|that|to|for|about|of|not|with|in|on|at|from|under|is|as|we|he|she|they|so|once|after|before|until|because|behind|beside|near|by|out|never|and|then|there|here|again|over|inside|outside|along|around|into)\b.*$", options)
let article = Regex(@"^(?:the|a|an|some|another|one)\s+(?:(?:nearest|first|next|closest)\s+)?", options)
let wordsOf (text: string) = Regex.Matches(text.ToLowerInvariant(), "[a-z]+") |> Seq.map _.Value |> Set.ofSeq

/// The last word of a trade in our tables: "goods clerk" is a clerk.
let trades = Tables.Trades.trades |> List.map (fun row -> (row.Trade.Split ' ' |> Array.last).ToLowerInvariant()) |> Set.ofList
let isMany (noun: string) = noun.EndsWith "s" || noun.EndsWith "men"
/// Lines that the runs play again and again.
let scripted = Regex("bribe the guard with money|fishwives about|customs officers about", options)

let storiesOf (file: string) =
    let folder = Path.GetDirectoryName file
    if File.Exists(Path.Combine(folder, "story.json")) then
        match Store.load (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
        | Ok story -> [ "", story.Pages ]
        | Error _ -> []
    else read file

let rowsOf file =
    try
        [| for story, pages in storiesOf file do
               let folded = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> Array.ofList
               let ordered = Array.ofList pages
               for index in 1 .. ordered.Length - 1 do
                   let page, before, after = ordered[index], folded[index], folded[index + 1]
                   if before.Combat.IsNone && after.Combat.IsNone then
                       for found in talk.Matches(Cues.outsideQuotes page.Input) do
                           let who = rest.Replace(found.Groups["who"].Value, "").Trim()
                           if article.IsMatch who then
                               let noun = (article.Replace(who, "").ToLowerInvariant().Split([| ' '; '\'' |], StringSplitOptions.RemoveEmptyEntries) |> Array.tryLast |> Option.defaultValue "")
                               let fits (person: Character) = (wordsOf $"{person.Name} {person.Concept} {person.Visual} {person.Description}").Contains noun
                               let present = after.Characters.Values |> Seq.filter (fun person -> (person.Location = after.PartyLocation || person.Location = before.PartyLocation) && not (List.contains person.Id after.Party)) |> List.ofSeq
                               let told = (wordsOf (page.Narration + " " + page.Beat)).Contains noun
                               let elsewhere = after.Characters.Values |> Seq.exists fits
                               let later =
                                   [ index + 1 .. min (index + 6) (ordered.Length - 1) ]
                                   |> List.tryFind (fun at -> folded[at + 1].Characters.Values |> Seq.exists (fun person -> not (after.Characters.ContainsKey person.Id) && fits person))
                               // The proposal: one person by a trade or a role, whom nobody here fits before the page.
                               let isProposed =
                                   not (isMany noun)
                                   && (trades.Contains noun || PlayersView.isRole noun)
                                   && not (before.Characters.Values |> Seq.exists (fun person -> person.Location = before.PartyLocation && fits person))
                               let isMade = present |> List.exists (fun person -> fits person && not (before.Characters.ContainsKey person.Id))
                               // How many of the next ten pages, in the same place, have the word in the player's line or the page's text.
                               let stays =
                                   [ index + 1 .. min (index + 10) (ordered.Length - 1) ]
                                   |> List.takeWhile (fun at -> folded[at + 1].PartyLocation = after.PartyLocation)
                                   |> List.filter (fun at -> (wordsOf (ordered[at].Input + " " + ordered[at].Narration)).Contains noun)
                                   |> List.length
                               let next = if index + 1 < ordered.Length then ordered[index + 1] else page
                               yield
                                   [ (if noun = "" then "none" elif present |> List.exists fits then (if isMade then "made now" else "here") elif elsewhere then "elsewhere" elif told then "TOLD, NOBODY" else "not on page")
                                     noun
                                     string present.Length
                                     (match later with Some at -> $"made {at - index} later" | None -> "-")
                                     (if (wordsOf next.Input).Contains noun then "asked again" else "-")
                                     (String.concat "; " (present |> List.map _.Name))
                                     (if isProposed then "asked" else "-")
                                     string stays
                                     (string (page.Requested |> List.exists _.IsCreateCharacter))
                                     (page.Requested
                                      |> List.choose (function
                                          | ChangeGold(_, gold) -> Some $"gold {gold}"
                                          | TransferItem _ -> Some "hands over"
                                          | _ -> None)
                                      |> String.concat ", ")
                                     (page.Rejected |> List.collect _.Errors |> String.concat " / ")
                                     page.Input
                                     page.Beat
                                     $"{Path.GetRelativePath(arguments[1], file)} {story} p{page.Number}" ] |]
    with error -> eprintfn "%s: %s" file error.Message; [||]

let all = files |> Array.Parallel.collect rowsOf
let rows = all |> Array.distinctBy (fun row -> row[1], row[12])
printfn "%d rows, %d different" all.Length rows.Length
printfn "%d turn pages" (files |> Array.Parallel.sumBy (fun file -> try storiesOf file |> List.sumBy (fun (_, pages) -> pages |> List.filter (fun page -> page.Number > 0) |> List.length) with _ -> 0))
printfn "%A" (rows |> Array.countBy (fun row -> row[0]))
File.WriteAllLines(arguments.Head, rows |> Array.map (List.map (fun text -> text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ")) >> String.concat "\t"))

// What the proposal would ask about, before the page is written.
let proposed = rows |> Array.filter (fun row -> row[6] = "asked")
printfn "the line is given on %d rows (%d different), %d of the different scripted" (all |> Array.filter (fun row -> row[6] = "asked")).Length proposed.Length (proposed |> Array.filter (fun row -> scripted.IsMatch row[11])).Length
let free = proposed |> Array.filter (fun row -> not (scripted.IsMatch row[11]))
printfn "%d without those: %A" free.Length (free |> Array.countBy (fun row -> row[0]))
printfn "%A" (free |> Array.countBy (fun row -> row[1]) |> Array.sortByDescending snd)
