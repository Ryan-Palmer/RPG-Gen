// #253 blind reader (docs/design/npc-agents.md §11): one sheet of talk-set pages from several runs, picked by one code
// rule on every arm (the scripted person is present and alive at the page's start), shuffled with the controls under
// random codes. The sheet shows only INPUT, WHO and NARRATION; the key (code -> source) goes to a separate file. No model.
//   dotnet fsi spikes/npc-agents-253/sheet.fsx <talk scenario folder> <controls.json> <runs root> <seed> <perRun>
//     <sheet.txt> <key.json> <run>[,<run>...]
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let talkFolder, controlsFile, root, seed, perRun, sheetFile, keyFile = args[0], args[1], args[2], int args[3], int args[4], args[5], args[6]
let runs = args[7].Split(',', StringSplitOptions.RemoveEmptyEntries) |> Array.toList

let addressed =
    Directory.GetFiles(talkFolder, "*.json")
    |> Array.map (fun file ->
        use document = JsonDocument.Parse(File.ReadAllText file)

        Path.GetFileNameWithoutExtension file,
        [ for name in document.RootElement.GetProperty("addressed").EnumerateArray() -> name.GetString() |> string ])
    |> Map.ofArray

let who (world: World) (person: Character) =
    let agenda =
        world.Notebook.Agendas.TryFind person.Id |> Option.map (fun wants -> $" Wants: {wants}") |> Option.defaultValue ""

    $"{person.Name}: {person.Concept}. Attitude toward the party: {person.Attitude}.{agenda}"

/// (source, input, who, narration)
let entries (run: string) =
    match Images.readSet (Path.Combine(root, run, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        [ for scenario, storySeed, pages in stories do
              let worlds =
                  pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

              for index, page in List.indexed pages do
                  if index > 0 && page.Round.IsNone && page.Input <> "" then
                      let world = worlds[index]

                      match addressed.TryFind scenario |> Option.bind (List.tryItem (index - 1)) with
                      | Some name ->
                          match Npc.candidates world |> List.tryFind (fun person -> person.Name = name) with
                          | Some person ->
                              yield $"{run} {scenario}/{storySeed} p{page.Number}", page.Input, who world person, page.Narration, person.Name
                          | None -> ()
                      | None -> () ]

let sampledNamed (run: string) =
    let rng = Random seed
    entries run |> List.sortBy (fun _ -> rng.Next()) |> List.truncate perRun

/// A run's sampled pages, and how many of them were eligible and how many narrations name the person.
let sampled (run: string) =
    let picked = sampledNamed run
    let naming = picked |> List.filter (fun (_, _, _, narration, name) -> PlayersView.named name narration) |> List.length
    printfn "%s: eligible %d, sampled %d, narration names the person %d" run (entries run).Length picked.Length naming
    picked |> List.map (fun (source, input, person, narration, _) -> source, input, person, narration)

/// Quotation marks made straight, so code's curly ones do not tell the arms apart.
let straight (text: string) =
    text.Replace("\u201C", "\"").Replace("\u201D", "\"").Replace("\u2018", "'").Replace("\u2019", "'")

/// The controls: a good one's page read from its run, a plant as written.
let controls =
    use document = JsonDocument.Parse(File.ReadAllText controlsFile)

    [ for control in document.RootElement.GetProperty("controls").EnumerateArray() do
          let text (name: string) = control.GetProperty(name).GetString() |> string
          let id, kind = text "id", text "kind"

          if kind = "plant" then
              yield $"control {kind} {id}", text "input", text "who", text "narration"
          else
              let run, scenario, storySeed, number = text "run", text "scenario", control.GetProperty("seed").GetInt32(), control.GetProperty("page").GetInt32()

              match Images.readSet (Path.Combine(root, run, "pages.jsonl")) with
              | Error error -> failwith error
              | Ok stories ->
                  let _, _, pages = stories |> List.find (fun (name, found, _) -> name = scenario && found = storySeed)
                  let page = pages |> List.find (fun page -> page.Number = number)
                  yield $"control {kind} {id}", page.Input, text "who", page.Narration ]

let rng = Random(seed + 1)
let letters = "ABCDEFGHJKLMNPQRSTUVWXYZ"

let all =
    (runs |> List.collect sampled) @ controls
    |> List.sortBy (fun _ -> rng.Next())
    |> List.mapi (fun index entry ->
        let code = String(Array.init 5 (fun _ -> letters[rng.Next letters.Length]))
        $"{code}{index % 10}", entry)

let sheet =
    all
    |> List.map (fun (code, (_, input, person, narration)) ->
        $"=== {code}\nINPUT: {straight input}\nWHO: {person}\nNARRATION:\n{straight narration}\n")
    |> String.concat "\n"

File.WriteAllText(sheetFile, sheet)

File.WriteAllText(
    keyFile,
    JsonSerializer.Serialize(all |> List.map (fun (code, (source, _, _, _)) -> dict [ "Code", code; "Source", source ]))
)

printfn "%d pages, %d controls" (all.Length - controls.Length) controls.Length
