// Could code tell? For each being without a name of their own that a page made: does a beat of the plan that is open now need a person whom the
// players have not heard named, and is the party at that beat's place? Beside it the readers' answer. No model.
//   dotnet fsi spikes/second-self/due.fsx <cases-numbered.json>
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let answers (file: string) =
    File.ReadAllLines $"spikes/second-self/{file}" |> Array.map (fun line -> let part = line.Split '\t' in part[0].Trim(), (part[1], part[2])) |> Map.ofArray

let a, b = answers "reader-a.tsv", answers "reader-b.tsv"
let text (one: JsonElement) (name: string) = string (one.GetProperty(name).GetString())
let cases = [ for one in JsonDocument.Parse(File.ReadAllText fsi.CommandLineArgs[1]).RootElement.EnumerateArray() -> one ]

for (run, story), some in cases |> List.groupBy (fun one -> text one "Run", text one "Story") do
    match StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" with
    | Error _ -> printfn $"cannot read {run}"
    | Ok found ->
        let pages = (found |> List.find (fun one -> $"{one.Scenario}/{one.Seed}" = story)).Pages
        for case in some do
            let number, id = case.GetProperty("Page").GetInt32(), text case "N"
            let before = pages |> List.filter (fun page -> page.Number < number) |> List.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
            let page = pages |> List.find (fun page -> page.Number = number)
            let after = Evolve.fold before (Evolve.pageEvents page)
            let told = pages |> List.filter (fun page -> page.Number < number) |> List.map _.Narration |> String.concat "\n"
            let made = text (case.GetProperty "Made") "Name"
            if case.GetProperty("ByPage").GetBoolean() && not (Names.isNamedPerson made) then
                match before.Arc with
                | None -> ()
                | Some arc ->
                    let act = arc.Beats |> List.filter (fun beat -> beat.Reached.IsNone && beat.Lost.IsNone) |> List.map _.Act |> List.fold min 9
                    let hits =
                        [ for beat in arc.Beats do
                              if beat.Act = act && beat.Reached.IsNone && beat.Lost.IsNone then
                                  let place = StoryArc.placeNeed arc.Cast beat |> Option.bind StoryArc.entityOf
                                  let isHere world = place = Some(EntityRef.Location world.PartyLocation)
                                  for entry in arc.Cast do
                                      if entry.Kind = CastPerson && List.contains entry.Key beat.Needs && not (PlayersView.named entry.Name told) then
                                          let who =
                                              match StoryArc.entityOf entry with
                                              | Some(EntityRef.Character one) -> before.Characters.TryFind one
                                              | _ -> None
                                          if who |> Option.forall (fun one -> one.Life <> Dead) then
                                              let where = match who with None -> "not made yet" | Some one when one.Location = before.PartyLocation -> "here" | Some _ -> "elsewhere"
                                              let isAim = StoryArc.aim before |> Option.exists (fun aim -> aim.Key = beat.Key)
                                              entry, where, (isHere before || isHere after), isAim, place.IsNone ]
                    let mark = if fst a[id] = fst b[id] then fst a[id] else fst a[id] + "/" + fst b[id]
                    if hits.IsEmpty then printfn $"{mark}\t{id}\tNOHIT\t{made}\t(A: {snd a[id]})"
                    for entry, where, here, aim, noPlace in hits do
                        let spot, isAim = (if here then "AT-PLACE" elif noPlace then "no-place" else "away"), (if aim then "AIM" else "-")
                        printfn $"{mark}\t{id}\t{spot}\t{isAim}\t{where}\t{made}\t? {entry.Name}: {entry.Role}\t(A: {snd a[id]})\t> {page.Input}"
