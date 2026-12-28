// The new rule on the saved endings (#570): what each ending would be now. The dice, the words and the answers of the
// saved pages stay as they are, so this shows the rule and not the pages. No model.
// Usage, after ends.fsx and a build: dotnet fsi spikes/danger-ends-570/replay.fsx
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let private rows = File.ReadLines ".run/ends.jsonl" |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement) |> List.ofSeq
let private text (row: JsonElement) (name: string) = row.GetProperty(name).GetString()

let private told foes =
    foes
    |> List.map (fun (_, how) ->
        match how with
        | Dangers.Yields.StandsDown -> "stands down"
        | Dangers.Yields.Goes _ -> "goes"
        | Dangers.Yields.LosesThem _ -> "loses them"
        | Dangers.Yields.HangsBack -> "hangs back"
        | Dangers.Yields.HoldsBack -> "holds back, the story's own")
    |> List.tryHead
    |> Option.defaultValue "nobody to give way"

let private found =
    [ for run, group in rows |> List.filter (fun row -> text row "Why" <> "a fight") |> List.groupBy (fun row -> text row "Run") do
          let stories = Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", run, "pages.jsonl")) |> Result.defaultValue []

          for row in group do
              for scenario, seed, pages in stories do
                  if $"{scenario}/{seed}" = text row "Story" then
                      let number = row.GetProperty("Page").GetInt32()
                      let before = pages |> List.filter (fun one -> one.Number < number)
                      let page = pages |> List.find (fun one -> one.Number = number)
                      let now = Evolve.ofPages before
                      let odds = [ for no in row.GetProperty("No").EnumerateArray() -> no.GetDouble() ]
                      let sure = not odds.IsEmpty && odds |> List.forall (fun no -> no >= 0.8)

                      let outcome =
                          match Dangers.givesWay before now page.Actions page.Rolls with
                          | Some reason -> $"on that page: {told (Dangers.yielding now reason)}"
                          | None ->
                              // The notebook as the plot step had it when it judged the page: the danger not yet moved.
                              let judged = before @ [ { page with Plotted = Some { (page.Plotted |> Option.defaultValue now.Notebook) with Danger = now.Notebook.Danger } } ]
                              let danger, _ = Dangers.after judged (Dangers.question judged) sure
                              let next = Evolve.ofPages (judged |> List.map (fun one -> if one.Number = number then { one with Plotted = one.Plotted |> Option.map (fun book -> { book with Danger = danger }) } else one))

                              match danger |> Option.map _.Stage with
                              | Some(DangerStage.Striking _) -> "it strikes next"
                              | Some(DangerStage.GivingWay _) ->
                                  let reason = if text row "Why" |> _.StartsWith("unfair") then Dangers.Reason.Elsewhere else Dangers.Reason.Before
                                  $"on the next page: {told (Dangers.yielding next reason)}"
                              | Some(DangerStage.Over _) when row.GetProperty("Here").GetBoolean() -> "over, the foe there"
                              | Some(DangerStage.Over _) -> "over, no foe there"
                              | other -> $"%A{other}"

                      yield text row "Why", outcome ]

for (why, outcome), count in found |> List.countBy id |> List.sort do
    printfn "%-28s %-55s %d" why outcome count
