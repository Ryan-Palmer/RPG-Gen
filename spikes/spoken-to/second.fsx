/// Lines put to "the innkeeper" of whom an earlier page of the same stay tells, while nobody here fits the word: would it be
/// sure to make them then? No model. The rows are for a person to read.
/// `dotnet fsi spikes/spoken-to/second.fsx <out.tsv> <folder>...`: every pages.jsonl below the folders. The rows are for a person to read.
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

let storiesOf (file: string) =
    let folder = Path.GetDirectoryName file
    if File.Exists(Path.Combine(folder, "story.json")) then
        match Store.load (Store.StoriesRoot(Path.GetDirectoryName folder)) (Path.GetFileName folder) with
        | Ok story -> [ "", story.Pages ]
        | Error _ -> []
    else read file

/// The last word of a trade: "goods clerk" is a clerk.
let trades = Tables.Trades.trades |> List.map (fun row -> (row.Trade.Split ' ' |> Array.last).ToLowerInvariant()) |> Set.ofList
let isTrade noun = trades.Contains noun || PlayersView.isRole noun
/// Not "the guard", who may be here as an officer.
let single = Regex(@"^(?:the)\s+(?:\S+\s+){0,2}\S+$", options)

let rowsOf file =
    try
        [| for story, pages in storiesOf file do
               let folded = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> Array.ofList
               let ordered = Array.ofList pages
               for index in 2 .. ordered.Length - 1 do
                   let page, before = ordered[index], folded[index]
                   if before.Combat.IsNone then
                       for found in talk.Matches(Cues.outsideQuotes page.Input) do
                           let who = rest.Replace(found.Groups["who"].Value, "").Trim()
                           let noun = who.ToLowerInvariant().Split([| ' '; '\'' |], StringSplitOptions.RemoveEmptyEntries) |> Array.tryLast |> Option.defaultValue ""
                           if single.IsMatch who && not (noun.EndsWith "s") && isTrade noun then
                               let fits (person: Character) = (wordsOf $"{person.Name} {person.Concept} {person.Visual} {person.Description}").Contains noun
                               let here = before.Characters.Values |> Seq.filter (fun person -> person.Location = before.PartyLocation) |> List.ofSeq
                               // The earlier pages of this stay that tell of them.
                               let told =
                                   [ index - 1 .. -1 .. 1 ]
                                   |> List.takeWhile (fun at -> folded[at + 1].PartyLocation = before.PartyLocation)
                                   |> List.filter (fun at -> (wordsOf ordered[at].Narration).Contains noun)
                               if not told.IsEmpty && not (here |> List.exists fits) then
                                   let others = here |> List.filter (fun person -> not (List.contains person.Id before.Party))
                                   yield
                                       [ noun
                                         string others.Length
                                         (String.concat "; " (others |> List.map (fun person -> $"{person.Name} ({person.Concept})")))
                                         (if before.Characters.Values |> Seq.exists fits then "elsewhere" else "-")
                                         String.Join(",", told)
                                         page.Input
                                         page.Beat
                                         ordered[told.Head].Beat
                                         $"{Path.GetRelativePath(arguments[1], file)} {story} p{page.Number}" ] |]
    with error -> eprintfn "%s: %s" file error.Message; [||]

let all = files |> Array.Parallel.collect rowsOf
let rows = all |> Array.distinctBy (fun row -> row[0], row[5], row[6])
printfn "%d rows, %d different, %d different lines" all.Length rows.Length (rows |> Array.distinctBy (fun row -> row[5])).Length
printfn "%A" (rows |> Array.countBy (fun row -> (if row[1] = "0" then "nobody else here" else "others here"), row[3]))
File.WriteAllLines(arguments.Head, rows |> Array.map (List.map (fun text -> text.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ")) >> String.concat "\t"))
