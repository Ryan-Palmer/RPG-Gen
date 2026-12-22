// #224: the people play could ask to join, from saved runs, for mark 3 of docs/design/companions.md section 11 (how many
// are eager). One item for each person of a scenario, as they knew the story on the last page they shared with the party.
// No model and no labels. Build first, then:
//   dotnet fsi spikes/companions-224/people.fsx <run folder> ... > evals/labelled/recruit-people.json
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../tests/RPGGen.Eval.Tests/bin/Debug/net11.0/RPGGen.Eval.dll"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Encodings.Web
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let wanted = 60

let ownsFront (world: World) (who: CharacterId) =
    world.Arc
    |> Option.exists (fun arc ->
        arc.Cast
        |> List.exists (fun entry ->
            StoryArc.entityOf entry = Some(EntityRef.Character who)
            && arc.Acts
               |> List.exists (fun act -> act.Ended.IsNone && act.Front.Owner = Some entry.Key)))

let lines =
    fsi.CommandLineArgs
    |> Array.toList
    |> List.tail
    |> List.collect (fun run ->
        match Jsonl.read<Harvest.RunLine> (Path.Combine(run, "pages.jsonl")) with
        | Ok lines -> lines |> List.map (fun line -> DirectoryInfo(run).Name, line)
        | Error problem -> failwithf "%A" problem)

let people =
    [ for (run, scenario, seed), group in
          lines |> List.groupBy (fun (run, line) -> run, line.Scenario, line.Seed) do
          let pages = group |> List.map (fun (_, line) -> line.Page)

          for number in 1 .. pages.Length do
              let past = List.truncate number pages
              let world = Evolve.ofPages past

              if world.Combat.IsNone then
                  for person in Asked.offered (PlayersView.world past world) [] do
                      if person.Attitude <> Hostile && not (ownsFront world person.Id) then
                          let view = AskPerson.view world past world.Characters[person.Id]
                          (scenario, person.Name), (run, seed, number - 1, AskedPrompts.known world view) ]

/// A fixed order that has nothing to do with the stories.
let mixed (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexString

let items =
    people
    |> List.groupBy fst
    |> List.map (fun ((scenario, name), seen) -> scenario, name, snd (List.last seen))
    |> List.sortBy (fun (scenario, name, _) -> mixed $"{scenario}/{name}")
    |> List.truncate wanted
    |> List.mapi (fun index (scenario, _, (run, seed, page, known)) ->
        {| id = $"p{index + 1:D2}"
           source = $"{run}/{scenario}/{seed}/{page}"
           name = known.Name
           concept = known.Concept
           description = known.Description
           attitude = known.Attitude
           holds = known.Holds
           wants = known.Wants
           owes = known.Owes
           seen = known.Seen
           latest = known.Latest |> Option.defaultValue "" |})

eprintfn "%d people, %d kept" (people |> List.distinctBy fst |> List.length) items.Length

let options =
    JsonSerializerOptions(WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

Console.OutputEncoding <- UTF8Encoding false
printfn "%s" (JsonSerializer.Serialize({| items = items |}, options))
