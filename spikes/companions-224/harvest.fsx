// #224: the companions play set, from a saved dev run whose scripts recruit nobody and part nobody. Each living member an
// exploration page names stands in for a companion (label stay), and each person play would ask about joining, were the
// arc's cast people MayJoin, is a no. No model. Build first, then:
//   dotnet fsi spikes/companions-224/harvest.fsx <run folder> > evals/labelled/companions-play.json
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Encodings.Web
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let run = fsi.CommandLineArgs[1]
let runName = DirectoryInfo(run).Name

let mayJoin (world: World) =
    let cast (entry: CastEntry) =
        { entry with
            MayJoin = entry.Kind.IsCastPerson }

    { world with
        Arc =
            world.Arc
            |> Option.map (fun arc ->
                { arc with
                    Cast = List.map cast arc.Cast }) }

let lines =
    match Jsonl.read<Harvest.RunLine> (Path.Combine(run, "pages.jsonl")) with
    | Ok lines -> lines
    | Error problem -> failwithf "%A" problem

let items =
    [ for (scenario, seed), group in lines |> List.groupBy (fun line -> line.Scenario, line.Seed) do
          let pages = group |> List.map _.Page

          for number in 1 .. pages.Length - 1 do
              let page = pages[number]

              if page.Round.IsNone then
                  let start = Evolve.ofPages (List.truncate number pages) |> mayJoin
                  let after = Evolve.fold start page.Events
                  let text = $"{page.Input}\n{page.Beat}"

                  let members =
                      after.Party
                      |> List.choose after.Characters.TryFind
                      |> List.filter (fun member' -> member'.Life = Alive && PlayersView.named member'.Name text)

                  // Whom the joining question, since deleted, would have been asked about.
                  let alongside =
                      { after with
                          Characters =
                              after.Characters
                              |> Map.map (fun _ person ->
                                  if person.Kind = NonPlayer && person.Location = start.PartyLocation then
                                      { person with
                                          Location = after.PartyLocation }
                                  else
                                      person) }

                  let joining =
                      if page.Requested |> List.exists _.IsStartFight then
                          []
                      else
                          Companions.joinable alongside
                          |> List.filter (fun person -> PlayersView.named person.Name text)

                  for who, companion, label in
                      [ for member' in members -> member', true, "stay"
                        for person in joining -> person, false, "no" ] do
                      {| source = $"{scenario} s{seed} p{page.Number}"
                         who = who.Name
                         companion = companion
                         party = CompanionCheck.partyBeside start who.Id
                         label = label
                         input = page.Input
                         beat = page.Beat |} ]
    |> List.mapi (fun index item -> {| item with id = $"p%03d{index + 1}" |})

let about =
    $"#224 companions play set (docs/design/companions.md section 10): every exploration page of {runName}, whose scripts recruit nobody and part nobody, made by spikes/companions-224/harvest.fsx on 22 Dec 2026 before any run. stay: a living member the page names, standing in for a companion. no: a person of the arc's cast play would ask about joining; these were read by hand. Frozen: change only in its own commit."

let options =
    JsonSerializerOptions(WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

printfn "%s" (JsonSerializer.Serialize({| about = about; items = items |}, options))
