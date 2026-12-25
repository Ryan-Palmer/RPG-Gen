// The spoken-to question (#379, docs/design/people-answer.md section 6) on the pages of saved story runs, as play asks it: does the
// player speak to somebody here? A line of an `answers` scenario is labelled by its `addressed`, a `talk` line always speaks to
// somebody; any other is printed with no label, to be read by hand.
// dotnet fsi spikes/people-answer-379/spokento.fsx <label> <run folder>...
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Item =
    { Source: string
      World: World
      Earlier: Page list
      Input: string
      Company: Character list
      Spoken: bool option }

/// The lines of the answers set and whether each speaks to somebody.
let labels =
    Map
        [ for file in Directory.GetFiles(Path.Combine(Context.repoRoot, "evals", "scenarios", "answers"), "*.json") do
              use scenario = JsonDocument.Parse(File.ReadAllText file)

              let strings (name: string) =
                  [ for one in scenario.RootElement.GetProperty(name).EnumerateArray() -> one.GetString() ]

              yield! List.zip (strings "script") (strings "addressed" |> List.map ((<>) "")) ]

let itemsOf run =
    [ for scenario, seed, pages in Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultWith failwith do
          for index, page in List.indexed pages do
              let earlier = List.truncate index pages

              if page.Number > 0 && page.Round.IsNone then
                  let world = Evolve.ofPages earlier
                  let company = if world.Combat.IsSome then [] else Asked.company (PlayersView.world earlier world)

                  if not company.IsEmpty then
                      { Source = $"{scenario} s{seed} p{page.Number}"
                        World = world
                        Earlier = earlier
                        Input = page.Input
                        Company = company
                        Spoken = if scenario.EndsWith "-talk" then Some true else labels.TryFind page.Input } ]

let label, runs =
    match fsi.CommandLineArgs |> Array.tail |> Array.toList with
    | label :: runs -> label, runs
    | [] -> failwith "usage: see the top of this file"

let items = runs |> List.collect itemsOf

let work =
    task {
        let! run = SetRun.start "spokento" "seen" $"{items.Length} pages" 1 label

        let! outcomes =
            items
            |> SetRun.ask run (fun _ item ->
                task {
                    let odds = Shared.askOdds run.Engine "spokencheck"

                    let! repliers, answered, _ =
                        SideQuestions.spokenTo Asked.nobodySpokenTo odds item.World item.Earlier item.Input item.Company CancellationToken.None

                    return
                        {| Source = item.Source
                           Input = item.Input
                           Spoken = item.Spoken
                           Answered = not repliers.IsEmpty
                           Yes = answered |> List.map (Option.bind (Map.tryFind "YES") >> Option.defaultValue nan >> fun odds -> round (odds * 100.0) / 100.0) |}
                })

        for spoken, pages in outcomes |> List.groupBy _.Spoken do
            let answered = pages |> List.filter _.Answered |> List.length
            printfn $"\nlabel {spoken}: {pages.Length} pages, {answered} let somebody answer"

            for input, same in pages |> List.groupBy _.Input do
                let yes = same |> List.map (fun page -> string page.Answered + string page.Yes)
                printfn $"  {input}\n      {yes}"

        return 0
    }

work.GetAwaiter().GetResult()
