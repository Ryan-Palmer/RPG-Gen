// #322, #317: the saved pages of seen.tsv (labelled by reading them) put through this build's Interpreter step again, each
// in its own story as it stood. NEEDS THE GPU (Gemma in LM Studio): ask first. After `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/ready-322/replay.fsx <runs folder> [--probe] [--every N] [--kind ready|move|attack] [--set still-refused.tsv]
// right: `ready` nobody is attacked, nothing is refused and the hero got ready; `move` neither attacked nor refused;
// `attack` a fight begins. --probe asks for the raw answer with odds and prints what stood at the start of each kind.
#load "../refs.fsx"

open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let arguments = fsi.CommandLineArgs |> Array.toList
let runs = arguments[1]

let option name =
    arguments |> List.tryFindIndex ((=) name) |> Option.map (fun index -> arguments[index + 1])

let every = option "--every" |> Option.map int |> Option.defaultValue 1
let probe = arguments |> List.contains "--probe"
let http = Cassette.httpClient Cassette.Live
let engine = Shared.create http Llm.defaults
(ModelGuard.detect "before the replay").Result |> ignore

let stories = System.Collections.Concurrent.ConcurrentDictionary<string, (string * int * Page list) list>()

let storiesOf run =
    stories.GetOrAdd(
        run,
        fun run ->
            match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
            | Ok read -> read
            | Error error -> failwith error
    )

let results =
    [ for line in File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, option "--set" |> Option.defaultValue "seen.tsv"))
                  |> Array.filter (fun line -> option "--kind" |> Option.forall line.StartsWith)
                  |> Array.indexed
                  |> Array.filter (fun (index, _) -> index % every = 0)
                  |> Array.map snd do
          let cells = line.Split '\t'
          let want, run, story, number, actor = cells[0], cells[1], cells[2], int cells[3], CharacterId cells[4]

          let _, seed, all =
              storiesOf run |> List.find (fun (name, seed, _) -> $"{name}/{seed}" = story)

          let page = all |> List.find (fun page -> page.Number = number)
          let pages = all |> List.filter (fun page -> page.Number < number)
          let world = Evolve.ofPages pages
          let view = Interpret.view world pages

          if probe then
              let schema, prompt = Interpret.interpretRequest world view page.Input

              match (Llm.jsonWithLogprobs http Llm.defaults Prompts.interpreter prompt "Interpretation" schema 800 CancellationToken.None).Result with
              | Error error, _ -> printfn "%s %s p%d: %s" want story number error
              | Ok reply, _ ->
                  printfn "%s | %s p%d %s | %s" want story number (Id.character actor) page.Input

                  // The first token with a letter after each "Kind" (the case name) and the next. The odds are from before
                  // the grammar is applied, so they show what the model would have written.
                  for index in reply.Tokens |> List.indexed |> List.filter (fun (_, (token, _)) -> token.Contains "Kind") |> List.map fst do
                      for token, tops in reply.Tokens
                                         |> List.skip (index + 1)
                                         |> List.skipWhile (fun (token, _) -> token |> Seq.forall (System.Char.IsLetter >> not))
                                         |> List.truncate 2 do
                          let shown =
                              tops
                              |> Map.toList
                              |> List.sortByDescending snd
                              |> List.truncate 6
                              |> List.map (fun (word, odds) -> $"{word} {odds:F2}")
                              |> String.concat ", "

                          printfn "    %-10s %s" token shown
          else
              match (Interpret.interpret engine world view page.Input CancellationToken.None).Result with
              | Error error, _, _ -> printfn "ERROR %s %s p%d: %s" want story number error
              | Ok(actions, trace), _, _ ->
                  let own = actions |> List.filter (fun action -> action.Actor = actor)
                  let played = Mechanics.run (Rng.seeded 11UL) world own
                  let struck = not (Combat.partyAttacks 11UL number world own).IsEmpty
                  let refused = played.Rolls |> List.exists _.IsRefused
                  let ready = own |> List.exists _.Kind.IsReady

                  let right =
                      match want with
                      | "ready" -> ready && not struck && not refused
                      | "move" -> not own.IsEmpty && not struck && not refused
                      | _ -> struck

                  let kinds kept =
                      kept
                      |> List.filter (fun (action: PlannedAction) -> action.Actor = actor)
                      |> List.map (fun action -> $"{action.Kind}".Replace("\n", " "))
                      |> String.concat " + "

                  printfn
                      "%s %-6s %s p%d %s | %s | raw %s | %s"
                      (if right then "ok  " else "MISS")
                      want
                      story
                      number
                      (Id.character actor)
                      page.Input
                      (kinds trace.Answer)
                      (kinds actions)

                  want, right, struck, refused, ready ]

for want, group in results |> List.groupBy (fun (want, _, _, _, _) -> want) do
    let count test = group |> List.filter test |> List.length

    printfn
        "%-6s right %d of %d; a fight %d, refused %d, ready %d"
        want
        (count (fun (_, right, _, _, _) -> right))
        group.Length
        (count (fun (_, _, struck, _, _) -> struck))
        (count (fun (_, _, _, refused, _) -> refused))
        (count (fun (_, _, _, _, ready) -> ready))
