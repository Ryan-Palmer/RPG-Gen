// #380, for the next test: where each saved story earns its first secret, and who is there to be asked. No model.
//   dotnet fsi spikes/first-mystery-380/places.fsx <arm>=<run folder>...     (after `dotnet build RPGGen.slnx`)
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

type Place =
    { Arm: string
      Story: string
      Last: int
      Earned: (int * string list) option }

let places =
    [ for arg in fsi.CommandLineArgs |> Array.skip 1 do
          let at = arg.IndexOf '='

          for scenario, seed, pages in
              Images.readSet (Path.Combine(arg.Substring(at + 1), "pages.jsonl")) |> Result.defaultWith failwith do
              let worlds =
                  pages
                  |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  |> List.tail

              let first = worlds |> List.tryPick (fun world -> List.tryHead world.Notebook.Secrets)

              let earned =
                  first
                  |> Option.bind (fun first ->
                      List.zip pages worlds
                      |> List.tryFind (fun (_, world) ->
                          world.Notebook.Secrets
                          |> List.exists (fun secret -> secret.Truth = first.Truth && secret.EarnedOn.IsSome)))

              { Arm = arg.Substring(0, at)
                Story = $"{scenario}-s{seed}"
                Last = (List.last pages).Number
                Earned =
                  earned
                  |> Option.map (fun (page, world) ->
                      page.Number,
                      World.present world
                      |> List.filter (fun person ->
                          person.Kind = NonPlayer && person.Life <> Dead && not (List.contains person.Id world.Party))
                      |> List.map _.Name) } ]

for place in places do
    let earned =
        place.Earned
        |> Option.map (fun (page, people) -> $"""page {page}: {String.concat ", " people}""")
        |> Option.defaultValue "never"

    printfn $"{place.Arm}\t{place.Story}\t{earned}"

for arm, own in places |> List.groupBy _.Arm do
    let earned = own |> List.choose _.Earned

    printfn
        $"{arm}: {own.Length} stories; earned {earned.Length}, by page 8 {earned |> List.filter (fun (page, _) -> page <= 8) |> List.length}; somebody there {earned |> List.filter (snd >> List.isEmpty >> not) |> List.length}"
