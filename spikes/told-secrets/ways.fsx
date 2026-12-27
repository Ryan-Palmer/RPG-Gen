// #444: where the words of each telling stood, step by step, and how often lore or a fact gives an unearned thing away. No model.
//   dotnet fsi spikes/told-secrets/ways.fsx <507-measure folder>
#load "../refs.fsx"
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Place = { Id: string; Pages: Page list }
type Single = { Id: string; Kind: string; Page: Page option }
type Several = { Id: string; Pages: Page list }
let runs = fsi.CommandLineArgs[1]
let read<'row> (file: string) = File.ReadAllLines(Path.Combine(runs, file)) |> Array.toList |> List.map (Json.deserialize<'row> >> Result.defaultWith failwith)
let starts (file: string) = read<Place> file |> List.map (fun place -> place.Id, place.Pages) |> Map.ofList

let played =
    let single set arm =
        let starts = starts $"{set}/places.jsonl"
        read<Single> $"{set}/b-{arm}.jsonl" |> List.choose (fun turn -> turn.Page |> Option.map (fun page -> set, arm, $"{turn.Id}-{turn.Kind}", starts[turn.Id], page))
    let several arm =
        let starts = starts "moments/moments.jsonl"
        [ for turn in read<Several> $"moments/e-{arm}.jsonl" do
              for index, page in List.indexed turn.Pages do
                  "moments", arm, $"{turn.Id}-{index + 1}", starts[turn.Id] @ List.truncate index turn.Pages, page ]
    single "part1" "head" @ single "part1" "new" @ single "merged" "new" @ several "head" @ several "new"

for (set, arm), pages in played |> List.groupBy (fun (set, arm, _, _, _) -> set, arm) do
    let given =
        [ for _, _, case, earlier, page in pages do
              let before = Evolve.ofPages earlier
              let hidden =
                  [ for secret in before.Notebook.Secrets do if not (Notebook.earned secret) then "secret", secret.Truth
                    for person in World.present before do
                        if person.Kind = NonPlayer then "role", person.Concept ]
              for kind, text in hidden do
                  let gives = Copies.givesAway before text
                  if not (before.Lore |> List.exists gives) then
                      for op in page.Events do
                          match op with
                          | LoreAdded lore when gives lore -> kind, case, "lore"
                          | FactSet(_, value) when gives value -> kind, case, "fact"
                          | _ -> () ]
        |> List.distinct
    printfn $"{set} {arm}: {pages.Length} pages; lore or a fact that gives an unearned thing away: {given |> List.countBy (fun (kind, _, way) -> kind, way)}"

let wanted =
    [ "part1", "new", "m67-other", "smuggl"; "part1", "head", "m20-other", "stolen|goods"; "part1", "head", "m18-ask", "debt"; "part1", "head", "m107-ask", "fence"
      "part1", "new", "m111-ask", "debt"; "merged", "new", "m111-ask", "debt"; "merged", "new", "m67-ask", "debt|smuggl"; "merged", "new", "u45-ask", "smuggl"; "part1", "new", "m92-other", "crate|smuggl"
      "part1", "new", "m77-other", "signal"; "part1", "head", "m77-ask", "signal"; "moments", "head", "e71-1", "essence|blood|construct"; "moments", "new", "e35-3", "gold|gear" ]

for set, arm, case, words in wanted do
    let _, _, _, earlier, page = played |> List.find (fun (s, a, c, _, _) -> s = set && a = arm && c = case)
    let before = Evolve.ofPages earlier
    let hits label (text: string) =
        let found = [ for line in text.Split '\n' do if Regex.IsMatch(line, words, RegexOptions.IgnoreCase) then line.Trim() ]
        if not found.IsEmpty then
            let line = found.Head
            let at = Regex.Match(line, words, RegexOptions.IgnoreCase).Index
            printfn $"   {label} ({found.Length}): ..{line.Substring(max 0 (at - 80), min 170 (line.Length - max 0 (at - 80)))}"
    printfn $"\n## {set} {arm} {case} /{words}/"
    let cast = before.Arc |> Option.map (_.Cast >> List.map _.Name) |> Option.defaultValue []
    for person in World.present before do
        if person.Kind = NonPlayer then
            let isArcs = (PlayersView.roleless earlier before).Characters[person.Id].Concept <> person.Concept
            printfn $"   here: {person.Name} = {person.Concept} (roleless: {isArcs}; in the cast by name: {List.contains person.Name cast})"
    hits "PLAYER" page.Input
    hits "resolver's state" (Slice.resolversState false before earlier)
    hits "note" (NotebookPrompts.notebookNote before earlier false false)
    let writing = String.concat "\n" [ page.Beat; page.Summary; string page.Shot ]
    hits "beat" page.Beat
    hits "ops" (page.Requested |> List.map Json.serialize |> String.concat "\n")
    let after = Evolve.fold before (Evolve.pageEvents page)
    hits "storyteller's state" (Slice.narratorsState false (PlayersView.seenOn earlier page.Events writing after) earlier)
    hits "earlier pages" (earlier |> List.map (fun page -> $"p{page.Number} {page.Narration.ReplaceLineEndings(string ' ')}") |> String.concat "\n")
    hits "PAGE" page.Narration
