// Pages of saved stories on which a truth has just been earned (#507, docs/design/earned-told-measure.md, part 2). One a
// story, in the order of a hash, no truth that an earlier step used, nobody of the party fallen, no fight. Unlike the
// places of part 1, nobody has to be there who could talk: in saved play nobody was on 169 of 270 (63%), so also here.
// No model.
//   dotnet fsi spikes/earned-507/moments.fsx <first day> <used.txt> <how many> <out.jsonl>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let from, count, out = fsi.CommandLineArgs[1], int fsi.CommandLineArgs[3], fsi.CommandLineArgs[4]
let used = File.ReadAllLines fsi.CommandLineArgs[2] |> Set.ofArray
let hash (text: string) = text |> Seq.fold (fun (sum: uint32) letter -> sum * 31u + uint32 letter) 7u

/// As places.fsx: older truths than three pages count as told, so that both builds' notes hold the same.
let known (truth: string) (pages: Page list) =
    let notebook = (Evolve.ofPages pages).Notebook

    let secrets =
        notebook.Secrets
        |> List.map (fun secret ->
            match secret.EarnedOn with
            | Some page when secret.Truth <> truth && pages.Length - page > 3 -> { secret with ToldOn = Some page }
            | _ -> secret)

    pages
    |> List.mapi (fun index page ->
        if index = pages.Length - 1 then { page with Plotted = Some { notebook with Secrets = secrets } } else page)

let moments =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name = Path.GetFileName folder

          if String.CompareOrdinal(name, from) >= 0 && name.StartsWith "2026" && File.Exists(Path.Combine(folder, "pages.jsonl")) then
              match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
              | Error _ -> ()
              | Ok stories ->
                  for scenario, seed, pages in stories do
                      match (try Some(Pacing.worldsOf pages) with _ -> None) with
                      | None -> ()
                      | Some worlds ->
                          let final = List.last worlds
                          let leads = final.Arc |> Option.map (fun arc -> arc.Beats |> List.map _.Lead) |> Option.defaultValue []

                          for secret in final.Notebook.Secrets do
                              match secret.EarnedOn with
                              | Some earned when earned < pages.Length && not (List.contains secret.Truth leads) && not (used.Contains secret.Truth) ->
                                  let world = worlds[earned]
                                  let closed = world.Arc |> Option.exists _.Closed.IsSome
                                  let allStand = world.Party |> List.forall (fun id -> Sheet.canAct world.Characters[id])
                                  let before = List.truncate (earned + 1) pages

                                  if world.Combat.IsNone && not closed && allStand && List.contains secret.Truth (Notebook.waiting world) then
                                      let company = Asked.company (PlayersView.world before world)
                                      $"{name} {scenario} {seed}", secret.Truth, before, company.Length
                              | _ -> () ]
    |> List.distinctBy (fun (_, truth, _, _) -> truth)
    |> List.sortBy (fun (_, truth, _, _) -> hash $"moment {truth}")
    |> List.distinctBy (fun (story, _, _, _) -> story)

let taken =
    let alone, inCompany = moments |> List.partition (fun (_, _, _, company) -> company = 0)
    let withPeople = min inCompany.Length (count - int (round (float count * 169.0 / 270.0)))

    List.truncate withPeople inCompany @ List.truncate (count - withPeople) alone
    |> List.sortBy (fun (_, truth, _, _) -> hash $"moment {truth}")
    |> List.mapi (fun index (story, truth, pages, company) ->
        {| Id = $"e{index + 1}"; Story = story; Truth = truth; Company = company; Pages = known truth pages |})

File.WriteAllLines(out, taken |> List.map Json.serialize)
printfn $"{moments.Length} moments in as many stories; {taken.Length} taken, {taken |> List.filter (fun moment -> moment.Company = 0) |> List.length} with nobody there to talk"
