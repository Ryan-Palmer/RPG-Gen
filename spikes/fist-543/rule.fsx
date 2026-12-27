// What the word rule of #543 does, offline: an UNARMED answer takes a held weapon only when the words tell of a blow with the
// body. No model. dotnet fsi spikes/fist-543/rule.fsx <output of list.fsx>
open System.IO
open System.Text.RegularExpressions

let bodily =
    Regex(
        @"\b(?:(?:sucker-?)?punch\w*|kick\w*|fists?|knuckles?|head-?butt\w*|elbow(?:s|ed|ing)?|knee(?:s|d|ing)?|bit(?:e|es|ing)|claw(?:s|ed|ing)?|scratch(?:es|ed|ing)?|tackl\w*|slap(?:s|ped)?|smack\w*|wrestl\w*|grappl\w*|strangl\w*|throttl\w*|chok(?:e|es|ed|ing)|stomp\w*|stamp\w*|uppercut\w*|backhand\w*|unarmed|bare-?(?:hand|knuckle|fist)\w*|bare hands?|with (?:his|her|their|my|a|an|both|one)(?: own)?(?: [\w-]+){0,2} (?:hands?|foot|feet|heels?|boots?|teeth|shoulders?|forehead|head|skull|palms?|shins?|thumbs?|fingers?|nails))\b",
        RegexOptions.IgnoreCase
    )

let read file = File.ReadLines file |> Seq.filter (fun line -> line <> "" && line[0] <> '#') |> Seq.map _.Split('\t') |> List.ofSeq
let here name = Path.Combine(__SOURCE_DIRECTORY__, name)

let blows = read fsi.CommandLineArgs[1]
let labels = read (here "labels.tsv") |> List.map (fun row -> (row[1], row[2]), row[0]) |> Map.ofList
// Rows: change, path, page, held, kind, run, story, number, hero, thing, weapons held, line, plan, act, strike asked, changed.
let staysUnarmed (row: string[]) = bodily.IsMatch row[13] || bodily.IsMatch row[11]
let isScope (row: string[]) = row[1] = "question" && row[3] = "held" && row[4] = "weapon"
let lost = blows |> List.filter (fun row -> row[0] = "LOST" && row[2] = "round")

printfn "The %d round blows made with no weapon, by label: all; hero holds the written weapon (the rule's reach); left unarmed by the rule" lost.Length

for label, rows in lost |> List.groupBy (fun row -> labels[row[8], row[11]]) |> List.sortBy fst do
    let reach = rows |> List.filter isScope
    let distinct = rows |> List.distinctBy (fun row -> row[8], row[11]) |> List.length
    printfn $"  {label}: {rows.Length} pages, {distinct} lines; reach {reach.Length}; stays unarmed {reach |> List.filter staysUnarmed |> List.length}"

    for row in reach do
        if staysUnarmed row <> (label = "body") then
            if label = "body" || staysUnarmed row then
                printfn $"      ? {row[8]} | {row[11]} | {row[13]}"

let marked rows = rows |> List.filter (fun (row: string[]) -> row[15] = "changed") |> List.length
let onQuestion = lost |> List.filter (fun row -> row[1] = "question")
printfn $"attackchanged marked on {marked onQuestion} of {onQuestion.Length} question pages"

for name, isIn in [ "strike question not asked", (fun (row: string[]) -> row[14] = "-"); "strike question asked", (fun row -> row[14] <> "-") ] do
    let rows = blows |> List.filter (fun row -> isScope row && isIn row)
    let gone = rows |> List.filter (fun row -> row[0] = "LOST")
    printfn $"{name}: {rows.Length} attacks with a held weapon written, lost {gone.Length}"

// The bound: UNARMED forced on every attack with a held weapon that was kept.
let kept = blows |> List.filter (fun row -> isScope row && row[0] = "SAME")
let wrong = kept |> List.filter staysUnarmed
printfn $"UNARMED forced on the {kept.Length} kept attacks: the rule would leave {wrong.Length} unarmed"
for row in wrong |> List.distinctBy (fun row -> row[13]) do printfn $"      {row[8]} | {row[11]} | {row[13]}"

if File.Exists(here "fresh.tsv") then
    for group, rows in read (here "fresh.tsv") |> List.groupBy (fun row -> row[0]) do
        let hit = rows |> List.filter (fun row -> bodily.IsMatch row[2])
        printfn $"fresh {group}: the rule reads a bodily blow in {hit.Length} of {rows.Length}"
        for row in rows do
            if bodily.IsMatch row[2] <> (group = "BODY") then printfn $"      {row[1]} | {row[2]}"

// Does the Interpreter's sentence name the weapon it chose, or a blow only a weapon makes?
let isNamed (row: string[]) =
    let weapon = Regex.Replace(row[9].ToLowerInvariant(), "^(long|short|war|quarter)", "")
    let act = Regex.Replace(row[13], "its bow|draws his knife", "") // the foe's

    Regex.IsMatch(act, $@"{Regex.Escape weapon}|\b(?:sword|blade|weapon|stab|shoot|shot|arrow|dagger|mace|hammer|staff)", RegexOptions.IgnoreCase)

for name, isIn in [ "names the weapon", isNamed; "does not", isNamed >> not ] do
    let rows = blows |> List.filter (fun row -> isScope row && isIn row)
    let gone = rows |> List.filter (fun row -> row[0] = "LOST")
    printfn $"the act {name}: kept {rows.Length - gone.Length}, lost {gone.Length}"
