// How far would a narrower recast reach (docs/design/plan-people.md section 8)? No model. Names and pronouns where the name table fits the
// world; elsewhere pronouns only, for a name that suits any sex; nobody near a word of sex.
// It needs `narrow.patch` on branch claude/plan-people-323-build.
// Run: dotnet fsi spikes/plan-people-323/narrow.fsx <runs folder> <first day, yyyymmdd> [--names]
#load "../refs.fsx"
#load "../act-journey/openings.fsx"
#load "checks.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open Openings

let runs, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let spikes = Path.Combine(__SOURCE_DIRECTORY__, "..")

let specs =
    [ for file in [ "act-journey/shut/worlds.json"; "event-place-469/worlds-k.json"; "event-place-469/worlds-l.json" ] do
          for world in JsonDocument.Parse(File.ReadAllText(Path.Combine(spikes, file))).RootElement.EnumerateArray() do
              written world ]
    |> Map.ofList

/// The 87 plans of the test, over 29 worlds.
let test =
    [ for file in [ "T2"; "U1"; "U2" ] do
          for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "run", file + ".jsonl")) do
              let node = JsonDocument.Parse(line).RootElement
              match Setup.opening specs[string (node.GetProperty("World").GetString())], Json.deserialize<Arc> (node.GetProperty("Arc").GetRawText()) with
              | Ok events, Ok arc -> Evolve.fold Evolve.empty events, [ ArcDrafted arc ]
              | other -> failwithf "%A" other ]

/// The plans that saved stories opened with: 14 worlds, nearly all of them two.
let saved =
    [ for dir in Directory.EnumerateDirectories runs do
          if String.CompareOrdinal(Path.GetFileName dir, first) >= 0 then
              for file in Directory.EnumerateFiles(dir, "pages.jsonl", SearchOption.AllDirectories) do
                  match File.ReadLines file |> Seq.tryHead with
                  | Some line when line.Contains "\"ArcDrafted\"" ->
                      let root = JsonDocument.Parse(line).RootElement
                      let body =
                          match root.TryGetProperty "Page" with
                          | true, page when page.ValueKind = JsonValueKind.Object -> page.GetRawText()
                          | _ -> line
                      match Json.deserialize<Page> body |> Result.toOption with
                      | Some page ->
                          let before = page.Events |> List.takeWhile (_.IsArcDrafted >> not)
                          yield Evolve.fold Evolve.empty before, page.Events |> List.filter (fun event -> event.IsArcDrafted || event.IsActDetailed)
                      | None -> ()
                  | _ -> () ]
    |> List.distinctBy (snd >> Checks.linesOf)

/// The worlds of the test where readers passed every new name. By their verdicts, so this is more than code could know.
let passed =
    set [ "Airship adventure"; "military fantasy"; "Epic steppe fantasy"; "Clockwork city heist"; "heist"; "miniature adventure"; "medieval fantasy"
          "school fantasy"; "urban fantasy"; "Science fantasy on a generation ship"; "Dungeon prison break"; "comic fantasy" ]

/// Names of one word that say a sex, judged by hand over the names of these plans (`--names`).
let sexedNames =
    set (File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "sexed-names.txt")) |> Seq.filter (fun line -> line <> ""))

/// Titles that `Recast` takes for a part of the name.
let titles = set [ "General"; "Lieutenant"; "Director"; "Auditor"; "Capitano"; "Technician"; "Choralist" ]

/// Kaelen is an invented name that the writer gives to men: open in the wide count, a man's in the strict one (`--strict`).
let strict = fsi.CommandLineArgs |> Array.contains "--strict"

let suits (own: string) =
    match own.Split ' ' |> List.ofArray |> List.skipWhile titles.Contains with
    | [ name ] -> not (sexedNames.Contains name) && not (strict && (name.StartsWith "Kael" || name = "Elian"))
    | _ -> false

if fsi.CommandLineArgs |> Array.contains "--names" then
    for name, count in
        test @ saved |> List.collect (snd >> Checks.castOf) |> List.filter (fun entry -> Checks.isSingle entry && entry.Pronouns = Some Pronouns.He)
        |> List.choose (_.Name >> Recast.own) |> List.countBy id |> List.sortByDescending snd do
        printf $"{name} {count}; "
else
    let row (label: string) (form: World -> Recast.Form) (plans: (World * Event list) list) =
        let results = plans |> List.map (fun (world, plan) -> world, plan, Recast.peopleAs (form world) world [] plan)
        let single pick = results |> List.collect (pick >> Checks.castOf >> List.filter Checks.isSingle)
        let changed = results |> List.collect (fun (_, before, after) -> Checks.changedPeople before after)
        let men = single (fun (_, before, _) -> before) |> List.filter (fun one -> one.Pronouns = Some Pronouns.He) |> List.length
        let moved = changed |> List.filter (fun (was, now) -> was.Pronouns <> now.Pronouns) |> List.length
        let faults = results |> List.collect (fun (_, before, after) -> Checks.faults before after) |> List.length
        printfn $"{label}: {plans.Length} plans; as written {single (fun (_, before, _) -> before) |> Checks.share}"
        printfn $"    recast {single (fun (_, _, after) -> after) |> Checks.share}; changed {changed.Length}, no longer he {moved} of {men}; faults {faults}"

    let byReaders (world: World) = passed.Contains world.Bible.Genre
    let byWord (world: World) = world.Bible.Genre.Contains("fantasy", StringComparison.OrdinalIgnoreCase)
    let narrow fits world = if fits world then Recast.Whole else Recast.PronounsOnly suits
    let one, two = test |> List.partition (fst >> byReaders)

    printfn "THE 87 PLANS OF THE TEST, 29 worlds"
    row "as built" (fun _ -> Recast.Built) test
    row "narrow, all" (narrow byReaders) test
    row "  (1) table fits, by the readers" (narrow byReaders) one
    row "  (2) all others" (narrow byReaders) two
    row "narrow, all, by the word fantasy" (narrow byWord) test
    row "pronouns only, everywhere" (fun _ -> Recast.PronounsOnly suits) test
    row "names and pronouns everywhere, nobody near a word of sex" (fun _ -> Recast.Whole) test
    printfn "THE SAVED PLANS, nearly all from two worlds, taken as (1)"
    row "as built" (fun _ -> Recast.Built) saved
    row "narrow, as (1)" (fun _ -> Recast.Whole) saved
    row "pronouns only, as (2)" (fun _ -> Recast.PronounsOnly suits) saved
    printfn "BOTH TOGETHER"
    row "narrow" (fun world -> if byReaders world || saved |> List.exists (fun (other, _) -> obj.ReferenceEquals(other, world)) then Recast.Whole else Recast.PronounsOnly suits) (test @ saved)

    printfn "THE WORD \"fantasy\" IN THE GENRE, against the readers"
    for genre, plans in test |> List.countBy (fun (world, _) -> world.Bible.Genre) do
        let word = genre.Contains("fantasy", StringComparison.OrdinalIgnoreCase)
        printfn $"  {genre}: {plans} plans; readers passed all {passed.Contains genre}; says fantasy {word}"
