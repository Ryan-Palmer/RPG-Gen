// #486 with the model: does the question of LeadStep (`LeadPrompts.sendsQuestion`) tell a clue that sends the party to the act's
// place from one that only names it? 12 labelled clues (sends.json), each asked twice, in both orders as play asks it.
// Marks, set before the run: at 0.8, of the 6 YES at least 5 pass, and of the 6 NO at most 2 pass. A failure is recorded and
// the question is not trusted: then the design's choice of four places comes back.
//   dotnet build src/RPGGen.Eval -o .run/sends-build ; bash spikes/lead-486/sends.sh   (through gpu.sh, once the coordinator says yes)
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Clue =
    { Id: string
      Place: string
      Says: string
      Label: string
      Why: string }

let clues = JsonSerializer.Deserialize<Clue list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "sends.json")))

if fsi.CommandLineArgs |> Array.contains "--check" then
    for clue in clues do
        printfn "%s %s\n%s\n" clue.Id clue.Label (LeadPrompts.sendsQuestion clue.Says clue.Place [ "YES"; "NO" ])
else
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "before the run").GetAwaiter().GetResult()
    printfn "mode: %A" mode

    let results =
        [ for clue in clues do
              for repeat in 1..2 do
                  let odds =
                      (Shared.yesNoOdds
                          engine
                          "arccheck"
                          ArcPrompts.checkRule
                          (LeadPrompts.sendsQuestion clue.Says clue.Place)
                          CancellationToken.None)
                          .GetAwaiter()
                          .GetResult()

                  let passes = Odds.allAtLeast 0.8 [ "YES"; "NO" ] "YES" odds
                  printfn "%s #%d label %s passes %b %A" clue.Id repeat clue.Label passes odds
                  clue, passes ]

    // A clue passes when either try does: a draft is let through by one YES.
    let passed label =
        results
        |> List.filter (fun (clue, passes) -> clue.Label = label && passes)
        |> List.distinctBy (fun (clue, _) -> clue.Id)
        |> List.length

    printfn "YES passed %d of 6 (mark: at least 5); NO passed %d of 6 (mark: at most 2)" (passed "YES") (passed "NO")
