// #276 step 1: which tie each frozen moment gets, from the question and from code alone (docs/design/ordinary-ties.md §3).
//   --check: no model; the set reads, and the question for the first moment of a set given by path.
//   otherwise (LM Studio only): writes picks.jsonl and summary.json to evals/runs/<stamp>-<label>, and read.md with key.json:
//   every tie of both arms, mixed, with the two people and the arc, for readers who are not told the arm.
// Usage, after `dotnet build src/RPGGen.Eval`:
//   dotnet fsi spikes/ties-276/pick.fsx <moments.jsonl> [--check | <label>]
#load "../refs.fsx"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Moment =
    { Key: string
      Scenario: string
      Seed: int
      Person: CharacterId
      Others: CastKey list
      Pages: Page list }

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let arguments = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let moments (file: string) =
    File.ReadAllLines file |> Array.toList |> List.map (Json.deserialize<Moment> >> Result.defaultWith failwith)

let worldOf (moment: Moment) = Evolve.ofPages moment.Pages
let nameOf (world: World) (tie: Tie) = (StoryArc.tryCast tie.To world.Arc.Value |> Option.get).Name

/// The ties of both arms in one order that says nothing of the arm: by a hash of the key and the words.
let sheet (picks: (Moment * Tie option * Tie option) list) =
    [ for moment, asked, plain in picks do
          let world = worldOf moment
          let person = world.Characters[moment.Person]

          let statements =
              [ asked, "question"; plain, "code" ]
              |> List.choose (fun (tie, arm) ->
                  tie |> Option.map (fun tie -> TiePrompts.words tie.Kind person.Name (nameOf world tie), arm))
              |> List.groupBy fst
              |> List.map (fun (words, arms) -> words, arms |> List.map snd)
              |> List.sortBy (fun (words, _) -> Rng.scenarioSeed (moment.Key + words) 1)

          moment, world, person, statements ]

let play (file: string) label =
    task {
        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let! mode = ModelGuard.detect "before the run"
        let folder = Path.Combine(RunsRoot.folder root, RunsRoot.runId label)
        Directory.CreateDirectory folder |> ignore
        let clock = Diagnostics.Stopwatch.StartNew()

        let! picks =
            moments file
            |> Shared.inOrder (fun moment ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {moment.Key}"
                    let world = worldOf moment
                    let person = world.Characters[moment.Person]

                    // Every question and its odds, for the record.
                    let ask: TieStep.Ask =
                        fun orders question ct ->
                            task {
                                let! odds = TieStep.asker engine orders question ct
                                File.AppendAllText(
                                    Path.Combine(folder, "odds.jsonl"),
                                    Json.serialize {| Key = moment.Key; Question = question orders.Head; Odds = odds |} + "\n")
                                return odds
                            }

                    let! asked = TieStep.pick ask world person CancellationToken.None
                    let plain = Ties.others world person |> List.tryHead |> Option.map (fun entry -> { Kind = TieKind.Friends; To = entry.Key })
                    return moment, asked, plain
                })

        let seconds = clock.Elapsed.TotalSeconds
        File.WriteAllLines(Path.Combine(folder, "picks.jsonl"), picks |> List.map (fun (moment, asked, plain) -> Json.serialize {| Key = moment.Key; Asked = asked; Plain = plain |}))

        let sheet = sheet picks

        let items =
            [ for index, (_, world, person, statements) in List.indexed sheet do
                  yield $"## M{index + 1}"
                  yield ArcPrompts.arcText world.Arc.Value
                  yield $"THE PERSON MET: {person.Name}: {person.Concept}"
                  yield "PEOPLE THEY COULD HAVE A TIE TO: " + (Ties.others world person |> List.map _.Name |> String.concat "; ")
                  yield "TIES:"
                  for number, (words, _) in List.indexed statements do
                      yield $"M{index + 1}.{number + 1} {words}."
                  yield "" ]

        File.WriteAllLines(Path.Combine(folder, "read.md"), items)

        let key =
            [ for index, (moment, _, _, statements) in List.indexed sheet do
                  for number, (words, arms) in List.indexed statements do
                      {| Id = $"M{index + 1}.{number + 1}"; Key = moment.Key; Words = words; Arms = arms |} ]

        File.WriteAllLines(Path.Combine(folder, "key.jsonl"), key |> List.map Json.serialize)
        let given = picks |> List.choose (fun (_, asked, _) -> asked)

        let summary =
            {| Set = Path.GetFileName file
               Settings = ModelGuard.recorded mode
               Moments = picks.Length
               Tied = given.Length
               Kinds = given |> List.countBy (_.Kind >> string)
               Seconds = seconds |}

        File.WriteAllText(Path.Combine(folder, "summary.json"), Json.serialize summary)
        printfn $"{Json.serialize summary}\nwritten: {folder}"
    }

match arguments with
| [ file; "--check" ] ->
    let moments = moments file
    printfn $"{moments.Length} moments"

    for moment in moments do
        if (Ties.others (worldOf moment) (worldOf moment).Characters[moment.Person] |> List.map _.Key) <> moment.Others then
            failwith $"{moment.Key}: the rule has changed since the set was frozen"

    // A question is printed only for a set that is not frozen.
    if not (Path.GetFullPath(file).Contains "evals") then
        let world = worldOf moments.Head
        let person = world.Characters[moments.Head.Person]
        printfn "%s\n\n%s" TiePrompts.rule (TiePrompts.question world person (Ties.others world person).Head TiePrompts.orders.Head)
| [ file; label ] -> (play file label).GetAwaiter().GetResult()
| _ -> eprintfn "usage: pick.fsx <moments.jsonl> [--check | <label>]"
