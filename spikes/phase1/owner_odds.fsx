// Spike (8 Dec), F# port of owner_odds.py: the owner side question measured with the shipped code itself
// (Objects.otherOwnerNamed, Prompts.ownerQuestion, Llm.firstWordOdds, Objects.someoneElses) on the eval fixtures,
// so the spike cannot drift from what the engine sends. Cases: every line in the three Interpreter sets where the
// guard fires on the phrase after a his/her/their/its, hand-labelled by who owns the thing.
// Build first (dotnet build RPGGen.slnx), then: dotnet fsi spikes/phase1/owner_odds.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))

/// Things that are the actor's own; every other case is someone else's.
let own =
    set [ "flask"; "mace"; "warhammer"; "breath"; "whip"; "academy seal ring"; "silver locket"; "brass key"; "chain"
          "signed writ"; "pilgrim's badge"; "silver badge"; "crowbar"; "holy symbol" ]

/// "Bram shows Old Tam his lantern" is Bram's own; "Mira asks Bram to lend her his lantern" is Bram's, not Mira's.
let ownLines = set [ "Bram shows Old Tam his lantern." ]

let phrase =
    Regex(@"\b(?:his|her|their|its)\s+((?:[a-z'-]+\s+){0,2}?[a-z'-]+)(?=\s+(?:at|on|over|to|from|with|for|up|and|while|into)\b|[.,]|$)")

let cases =
    [ for file in [ "interpreter.json"; "interpreter-confirm.json"; "interpreter-owner.json" ] do
          use doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "evals", "labelled", file)))

          for it in doc.RootElement.GetProperty("items").EnumerateArray() do
              let fixture = it.GetProperty("fixture").GetString() |> string
              let input = it.GetProperty("input").GetString() |> string
              let w = RPGGen.Eval.Fixtures.world fixture

              let actor =
                  w.Characters.Values
                  |> Seq.filter (fun c -> c.Kind = PlayerCharacter)
                  |> Seq.tryFind (fun c -> input.StartsWith(c.Name, StringComparison.OrdinalIgnoreCase))

              match actor with
              | None -> ()
              | Some a ->
                  for m in phrase.Matches(input.ToLowerInvariant()) do
                      let thing = m.Groups[1].Value

                      if thing <> "look" && Objects.otherOwnerNamed w a.Id input thing then
                          let truth = if own.Contains thing || ownLines.Contains input then "OWN" else "OTHER"
                          yield a, thing, input, truth ]

let http = new HttpClient()

let ask (actor: Character) thing input =
    [ for order in Prompts.ownerOrders ->
          let odds, _ =
              (Llm.firstWordOdds http Llm.defaults "ownercheck" Prompts.ownerRule
                  (Prompts.ownerQuestion actor.Name thing input order) [ "OWN"; "OTHER" ] CancellationToken.None).Result

          odds ]

let other (odds: Map<string, float> option) =
    match odds with
    | Some m ->
        let get k = m.TryFind k |> Option.defaultValue 0.0
        sprintf "%.2f" (get "OTHER" / max 1e-9 (get "OWN" + get "OTHER"))
    | None -> "none"

let answers =
    [ for actor, thing, input, truth in cases ->
          let odds = ask actor thing input
          let got = if Objects.someoneElses odds then "OTHER" else "OWN"
          let flag = if got = truth then "" else "   <-- WRONG"
          printfn $"""want {truth,-5} got {got,-5} p(other) {String.Join("/", odds |> List.map other)} | [{thing}] {input}{flag}"""
          truth, got ]

/// truth -> (right, total)
let tally =
    answers
    |> List.fold
        (fun (m: Map<string, int * int>) (truth, got) ->
            let right, total = m.TryFind truth |> Option.defaultValue (0, 0)
            m.Add(truth, ((if got = truth then right + 1 else right), total + 1)))
        Map.empty

let score k =
    tally.TryFind k |> Option.map (fun (r, t) -> $"{r}/{t}") |> Option.defaultValue "0/0"

printfn $"""{Environment.NewLine}threshold {Objects.ownerThreshold}: OWN right {score "OWN"}, OTHER right {score "OTHER"}"""
