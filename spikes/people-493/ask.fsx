/// #493: Beside's own question (#573), word for word, on the people it is not asked about today.
/// dotnet fsi spikes/people-493/ask.fsx draw <first day> <set.jsonl>          no model
/// dotnet fsi spikes/people-493/ask.fsx run <set.jsonl> <out.jsonl>           GPU: only through .run/gpu.sh
/// SHORT: the log has them elsewhere and the page calls them by a part of their name ("Silas" for Silas the Sullen).
/// BEAT: the log has them elsewhere and only the plan names them. ASKED: Beside asks about them today; left out of the run.
/// HERE: the log has them beside the party (for #589).
#r "../../.run/people/bin/RPGGen.Core.dll"
#r "../../.run/people/bin/RPGGen.Engine.dll"
#r "../../.run/people/bin/RPGGen.Eval.dll"

open System
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item =
    { Id: string
      Kind: string
      Run: string
      Story: string
      Page: int
      Who: string
      Heroes: string
      Input: string
      Before: string
      Beat: string
      Text: string
      Named: bool }

let says (text: string) (word: string) = text.Contains(word, StringComparison.OrdinalIgnoreCase)
let args = fsi.CommandLineArgs

let draw first out =
    let rows =
        [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
              let run = Path.GetFileName folder

              if String.CompareOrdinal(run, first) >= 0 then
                  for story in StoryJudge.readStories folder |> Result.defaultValue [] do
                      let pages = Array.ofList story.Pages

                      if pages.Length >= 4 then
                          for number in 1 .. pages.Length - 1 do
                              let page = pages[number]

                              if page.Round.IsNone then
                                  let before = Evolve.ofPages (List.ofArray pages[0 .. number - 1])
                                  let after = Evolve.ofPages (List.ofArray pages[0..number])
                                  let told = Cues.outsideQuotes page.Narration
                                  let beat = Cues.outsideQuotes page.Beat

                                  if before.Combat.IsNone && after.Combat.IsNone then
                                      for person: Character in after.Characters.Values do
                                          let others =
                                              [ for other in after.Characters.Values do
                                                    if other.Id <> person.Id && other.Life <> Dead then
                                                        EntityRef.Character other.Id, other.Name
                                                for place in after.Locations.Values do
                                                    EntityRef.Location place.Id, place.Name ]

                                          let opens =
                                              PlayersView.opens others (EntityRef.Character person.Id, person.Name)

                                          let whole (text: string) = says text person.Name

                                          let inAnother =
                                              after.Characters.Values
                                              |> Seq.exists (fun other ->
                                                  other.Id <> person.Id
                                                  && other.Life <> Dead
                                                  && says other.Name person.Name)

                                          match before.Characters.TryFind person.Id with
                                          | Some was when
                                              person.Kind = NonPlayer
                                              && person.Life <> Dead
                                              && person.Attitude <> Hostile
                                              && not (Sheet.held person)
                                              && not inAnother
                                              && was.Location = person.Location
                                              && (whole told || whole beat || opens told || opens beat)
                                              ->
                                              let kind =
                                                  if person.Location = after.PartyLocation then
                                                      if before.PartyLocation = after.PartyLocation then
                                                          "HERE"
                                                      else
                                                          "MET"
                                                  elif whole told then
                                                      "ASKED"
                                                  elif opens told then
                                                      "SHORT"
                                                  else
                                                      "BEAT"

                                              { Id = ""
                                                Kind = kind
                                                Run = run
                                                Story = $"{story.Scenario}:{story.Seed}"
                                                Page = number
                                                Who = person.Name
                                                Heroes =
                                                  after.Party
                                                  |> List.choose after.Characters.TryFind
                                                  |> List.map _.Name
                                                  |> Names.joinAnd
                                                Input = page.Input
                                                Before = pages[number - 1].Narration
                                                Beat = page.Beat
                                                Text = page.Narration
                                                Named = whole told || opens told }
                                          | _ -> () ]
        |> List.distinctBy (fun item -> item.Who, item.Text)
        |> List.mapi (fun index item -> { item with Id = $"q{index:D4}" })

    printfn "%A" (rows |> List.countBy _.Kind)
    File.WriteAllLines(out, rows |> List.map Json.serialize)

let run (set: string) (out: string) =
    let engine = Shared.create (Cassette.httpClient Cassette.Live) Llm.defaults
    let mode = (ModelGuard.detect "the person question").Result
    let clock = Diagnostics.Stopwatch.StartNew()

    let done' =
        if File.Exists out then
            File.ReadAllLines out |> Set.ofArray |> Set.map (fun line -> line.Substring(7, 5))
        else
            Set.empty

    let items =
        File.ReadAllLines set
        |> Array.choose (Json.deserialize<Item> >> Result.toOption)
        |> Array.filter (fun item -> item.Kind <> "ASKED" && not (done'.Contains item.Id))

    for item in items do
        // Named only by the plan: the plan is read before the page.
        let page = if item.Named then item.Text else item.Beat + "\n\n" + item.Text

        let odds order =
            let question = BesidePrompts.question item.Heroes item.Who item.Before page order

            let found, _ =
                (Shared.askSecretOdds
                    engine
                    "besidecheck"
                    BesidePrompts.rule
                    question
                    Beside.letters
                    CancellationToken.None)
                    .Result

            found
            |> Option.map (fun map ->
                List.zip Beside.letters order
                |> List.map (fun (letter, where) -> string where, Map.tryFind letter map |> Option.defaultValue 0.0)
                |> Map.ofList)

        let first = odds Beside.orders[0]
        // For the list of #589 the other order only when the first is not surely "with": most are.
        let sure = first |> Option.exists (fun map -> map["With"] >= 0.95)
        let all = if sure && item.Kind = "HERE" then [ first ] else [ first; odds Beside.orders[1] ]
        File.AppendAllText(out, Json.serialize {| Id = item.Id; Odds = all |} + "\n")

    printfn "done %A, %d items in %.0f s" mode items.Length clock.Elapsed.TotalSeconds

match args[1] with
| "draw" -> draw args[2] args[3]
| _ -> run args[2] args[3]
