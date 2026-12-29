// #563: pages that tell the death of somebody (not a hero) whom the log keeps alive. No model. A net of words, off round pages;
// the hits are for a person to read. dotnet fsi count.fsx <out.jsonl>
#load "count-read.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine
open ``Count-read``

let words pattern = Regex(pattern, RegexOptions.IgnoreCase ||| RegexOptions.Compiled)

let sure =
    words
        @"\b(?:dies|died|dying breath|is dead|are dead|was dead|dead (?:man|woman|body|eyes|weight)|lies dead|lay dead|falls dead|fell dead|drops dead|dropped dead|lifeless\w*|corpses?|cadaver|bod(?:y|ies) of|the body|his body goes|slain|slays|slew|kills?|killed|murder(?:s|ed)|last breath|final breath|breathes? (?:his|her|their|its) last|breathed (?:his|her|their|its) last|stops? breathing|stopped breathing|no longer breath\w+|no pulse|passe[sd] away|perish\w*|expire[sd]?|executed|beheaded|throat (?:is |was )?(?:cut|slit)|bleeds? out|bled out|drown(?:s|ed)|death rattle|life (?:leaves|left|fades|faded|drains|drained|ebbs|ebbed)|light (?:leaves|left|fades|faded|goes out)[^.]{0,30} eyes|glassy eyes|unseeing|remains of|crushed to death|to death)\b"

let sentences (text: string) = Regex.Split(text, @"(?<=[.!?][""”’*]?)\s+") |> Array.toList

/// Deaths told without such a word ("one final, rattling gasp", "goes still"). Heroes hold their breath too, so these count
/// only in a sentence that names no hero, with somebody there.
let quiet =
    words
        @"\b(?:(?:final|last),? (?:\w+,? ){0,3}(?:breath|gasp|gurgle|rattle|rasp|shudder|sigh|word)|(?:goes|went|falls|fell|lies|lay|is|was|him|her|them) (?:perfectly |completely |utterly |deathly |forever |finally )?(?:still|motionless|limp|cold|unmoving)\b|(?:breath\w*|chest|heart|heartbeat|struggles?)[^.]{0,30}(?:stills|stilled|stops|stopped|ceases|ceased)|(?:he|she|they|it) (?:is|are|was|were) (?:gone|dead)|(?:eyes|gaze)[^.]{0,40}(?:glaz\w+ over|sightless|(?:gray|grey|weeping|empty) sky|at nothing|dull|vacant)|beyond (?:help|saving)|succumb\w*|the (?:body|corpse|dead)\b|(?:his|her|their|man's|woman's|traveler's|scavenger's|messenger's|courier's|guard's) (?:body|corpse)|life (?:slip|drain|ebb|leav|fad)\w*|collapses?|crumples?|crumpled|snaps? (?:his|her|their) neck|(?:is|are) no more)\b"

/// The words that a page may call somebody by: those of the name, and the last noun of the concept.
let calls (person: Character) =
    let concept = person.Concept.Split([| ','; ';' |])[0] |> Text.words |> Seq.toList |> List.tryLast |> Option.toList

    (Text.words person.Name |> Seq.toList) @ concept
    |> List.filter (fun word -> word.Length > 2 && not (List.contains word [ "the"; "old"; "young"; "and"; "with"; "from"; "who"; "his"; "her" ]))
    |> List.distinct

let runs =
    [| for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do Path.GetFileName folder, Path.Combine(folder, "pages.jsonl")
       for folder in (if Directory.Exists ".run/dead-563/stories" then Directory.GetDirectories ".run/dead-563/stories" else [||]) do "OWN " + Path.GetFileName folder, Path.Combine(folder, "pages.jsonl") |]
    |> Array.filter (snd >> File.Exists)

let scan (run: string, file: string) =
    [ for story, pages in read file do
          let worlds = pages |> List.scan (fun world page -> try Evolve.fold world (Evolve.pageEvents page) with _ -> world) Evolve.empty
          for page, (before, world) in List.zip pages (List.pairwise worlds) do
              if page.Number > 0 then
                  let key = page.Input + "\n" + page.Narration
                  let isOff = page.Round.IsNone
                  let heroes = Cues.wholeWords ("nobody" :: (world.Party |> List.map (fun id -> Regex.Escape world.Characters[id].Name)))

                  let hits =
                      if not isOff then []
                      else
                          let lines =
                              [ for source, text in [ "beat", page.Beat; "page", page.Narration ] do
                                    let all = sentences text
                                    for index, line in List.indexed all do
                                        if sure.IsMatch line then source, (if index > 0 then all[index - 1] else ""), line
                                        elif quiet.IsMatch line && not (heroes.IsMatch line) then "quiet " + source, (if index > 0 then all[index - 1] else ""), line ]
                          if lines.IsEmpty then []
                          else
                              [ for person in world.Characters.Values do
                                    if not (List.contains person.Id world.Party) && person.Life <> Dead then
                                        let isHere =
                                            person.Location = world.PartyLocation
                                            || (before.Characters.TryFind person.Id |> Option.exists (fun was -> was.Location = before.PartyLocation))
                                        let called = Cues.wholeWords (calls person |> List.map Regex.Escape)
                                        let named = calls person <> []
                                        let told = lines |> List.filter (fun (source: string, previous, line) -> named && (isHere || not (source.StartsWith "quiet")) && (called.IsMatch line || (isHere && called.IsMatch previous)))
                                        if not told.IsEmpty then
                                            {| Name = person.Name; Id = string person.Id; Concept = person.Concept; Life = string person.Life; Hp = $"{person.Hp.Current}/{person.Hp.Max}"; Here = isHere
                                               Lines = told |> List.map (fun (source, previous, line) -> $"[{source}] {previous} || {line}") |} ]
                  {| Run = run; Story = story; Page = page.Number; Last = pages.Length - 1; Off = isOff; Key = key; Input = page.Input; Beat = page.Beat; Narration = page.Narration; Hits = hits |} ]

let out = (List.ofArray fsi.CommandLineArgs)[1]
let found = Array.zeroCreate runs.Length
// Half of the cores: other sessions work on this PC.
Parallel.For(0, runs.Length, ParallelOptions(MaxDegreeOfParallelism = 8), fun index -> found[index] <- (try scan runs[index] with error -> eprintfn $"{fst runs[index]}: {error.Message}"; [])) |> ignore
let all = found |> Seq.collect id |> Seq.distinctBy _.Key |> Seq.toList
File.WriteAllLines(out, all |> List.filter (fun row -> not row.Hits.IsEmpty) |> List.map (fun row -> JsonSerializer.Serialize row))
let off = all |> List.filter _.Off
printfn $"stories files {runs.Length}, different pages {all.Length}, off a fight {off.Length}, with a hit {off |> List.filter (fun row -> not row.Hits.IsEmpty) |> List.length}, somebody there {off |> List.filter (fun row -> row.Hits |> List.exists _.Here) |> List.length}"
