// Spike (9 Dec, issue #4): the slip side question measured with the shipped wording (Prompts.slipRule /
// slipQuestion / slipOrders, Llm.firstWordOdds). Cases: bludgeoning Damage from pre-Fall dev story runs
// (slip_cases.fsx), labelled by hand in slip_labelled.json (SLIP, KEEP, or UNCLEAR, shown but not scored); or the
// blind slip_fresh.json. For each case, the SLIP share of SLIP + STRUCK + FALL in both orders (0 when the three hold
// under half the mass), with and without the player's words; then, per framing, the score at several thresholds
// (drop only when every order's SLIP share reaches the threshold).
// Build first (dotnet build RPGGen.slnx), then: dotnet fsi spikes/phase1/slip_odds.fsx [cases.json] [input|beat|both]
#load "../refs.fsx"

open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Engine

let casesFile =
    fsi.CommandLineArgs
    |> Array.tryItem 1
    |> Option.defaultValue (Path.Combine(__SOURCE_DIRECTORY__, "slip_labelled.json"))

let framings =
    match fsi.CommandLineArgs |> Array.tryItem 2 with
    | Some "input" -> [ "input" ]
    | Some "beat" -> [ "beat" ]
    | _ -> [ "beat"; "input" ]

type Case =
    { Name: string
      Input: string
      Beat: string
      Label: string }

let cases =
    JsonSerializer.Deserialize<Case list>(File.ReadAllText casesFile, JsonSerializerOptions(PropertyNameCaseInsensitive = true))

let http = new HttpClient()
let answers = [ "SLIP"; "STRUCK"; "FALL" ]

/// The SLIP share in one order (0 when no odds came back or the three answers hold under half the mass).
let slipShare (framing: string) (case: Case) (order: string list) =
    let input = if framing = "input" then Some case.Input else None

    let odds, _ =
        (Llm.firstWordOdds http Llm.defaults "slipcheck" Prompts.slipRule
            (Prompts.slipQuestion case.Name input case.Beat order) answers CancellationToken.None)
            .Result

    match odds with
    | Some found ->
        let get key = found.TryFind key |> Option.defaultValue 0.0
        let mass = answers |> List.sumBy get
        if mass < 0.5 then 0.0 else get "SLIP" / mass
    | None -> 0.0

for framing in framings do
    printfn $"=== framing: {framing}"

    let measured =
        [ for case in cases ->
              let shares = Prompts.slipOrders |> List.map (slipShare framing case)
              let shown = shares |> List.map (sprintf "%.2f") |> String.concat "/"
              printfn $"{case.Label,-8} SLIP {shown} | {case.Name} | {case.Input}"
              case, List.min shares ]

    printfn ""

    for threshold in [ 0.5; 0.6; 0.7; 0.8; 0.9; 0.95 ] do
        let dropped label =
            measured |> List.filter (fun (case, share) -> case.Label = label && share >= threshold) |> List.length

        let total label = measured |> List.filter (fun (case, _) -> case.Label = label) |> List.length

        printfn
            $"""{framing} threshold {threshold:F2}: SLIP dropped {dropped "SLIP"}/{total "SLIP"}, KEEP dropped (wrong) {dropped "KEEP"}/{total "KEEP"}, UNCLEAR dropped {dropped "UNCLEAR"}/{total "UNCLEAR"}"""

    printfn ""
