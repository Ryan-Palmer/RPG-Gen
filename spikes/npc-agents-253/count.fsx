// #253, offline: how often a dev turn page has someone the party could address, and how often that person has an
// agenda or an arc aim. Sizes the blind read (docs/design/npc-agents.md §10-11). No model.
//   dotnet fsi spikes/npc-agents-253/count.fsx <run folder> [<run folder> ...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Eval

let talkWords = [ "ask"; "tell"; "say"; "speak"; "talk"; "greet"; "question"; "persuade"; "bargain"; "offer"; "buy"; "pay"; "threaten"; "convince"; "plead"; "haggle"; "hire"; "\"" ]

for folder in fsi.CommandLineArgs |> Array.skip 1 do
    match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
    | Error error -> failwith error
    | Ok stories ->
        let rows =
            [ for _, _, pages in stories do
                  let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone && page.Input <> "" then
                          let world = worlds[index]
                          let people =
                              PlayersView.present world
                              |> List.filter (fun person ->
                                  not (List.contains person.Id world.Party) && person.Life = Alive)
                          let arcWants (person: Character) =
                              world.Arc
                              |> Option.exists (fun arc ->
                                  arc.Cast
                                  |> List.exists (fun entry ->
                                      entry.Bound |> Option.exists (fun (entity, _) -> entity = EntityRef.Character person.Id)
                                      && entry.Wants.IsSome))
                          let lower = page.Input.ToLowerInvariant()
                          let named = people |> List.exists (fun person -> PlayersView.named person.Name page.Input)
                          let talky = talkWords |> List.exists lower.Contains
                          yield
                              people.Length > 0,
                              people |> List.exists (fun person -> world.Notebook.Agendas.ContainsKey person.Id),
                              people |> List.exists arcWants,
                              people.Length > 0 && (named || talky) ]
        let count pick = rows |> List.filter pick |> List.length
        printfn "%s: turn pages %d; someone present %d; with an agenda %d; with arc wants %d; likely addressed %d"
            (System.IO.Path.GetFileName folder) rows.Length
            (count (fun (present, _, _, _) -> present))
            (count (fun (_, agenda, _, _) -> agenda))
            (count (fun (_, _, wants, _) -> wants))
            (count (fun (_, _, _, addressed) -> addressed))
