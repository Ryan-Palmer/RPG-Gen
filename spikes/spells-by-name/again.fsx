// The evenings' pages asked again by this build, three times each (plain-casts.md section 9, right-target.md). NEEDS THE GPU: only through
// .run/gpu.sh; with `check` in place of the out folder it only loads them. dotnet fsi again.fsx <lines.json> <stories' folder> <out>|check <times>
#load "../refs.fsx"
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

/// `Line`: other words for that page, or "" for its own. `Spared`: who must not be struck. `Spell`: what must be cast, or "".
type Again =
    { Id: string; Story: string; Page: int; Line: string; Hero: string; Spell: string; Spared: string list }

let lines: Again list = File.ReadAllText fsi.CommandLineArgs[1] |> Json.deserialize |> Result.defaultWith failwith
let folder, out, times = fsi.CommandLineArgs[2], fsi.CommandLineArgs[3], int fsi.CommandLineArgs[4]

let before (line: Again) =
    let story = Store.load (Store.StoriesRoot folder) line.Story |> Result.defaultWith failwith
    let earlier, rest = story.Pages |> List.partition (fun page -> page.Number < line.Page)
    story.Header, earlier, (if line.Line = "" then rest.Head.Input else line.Line)

if out = "check" then
    for line in lines do
        let _, earlier, input = before line
        let world = Evolve.ofPages earlier
        printfn "%s: %d pages, %s\n   %A" line.Id earlier.Length input
            [ for who in line.Spared ->
                  let person = world.Characters[CharacterId who]
                  who, person.Life, person.Attitude, person.Location = world.PartyLocation, world.Bound.ContainsKey(CharacterId who) ]
else
    Directory.CreateDirectory out |> ignore
    let http = Cassette.httpClient (Cassette.Record(Path.Combine(out, "replies")))
    let engine = { Shared.create http Llm.defaults with Notebook = true }

    for time in 1..times do
        for line in lines do
            try
                let header, earlier, input = before line
                let world = Evolve.ofPages earlier
                let sent = { Shared.PlayerTurn.first input with Answering = true }

                match (Pipeline.turnOrAsk engine header earlier sent ignore CancellationToken.None).Result with
                | Ok(Shared.Written page) ->
                    File.WriteAllText(Path.Combine(out, $"{line.Id}-{time}.json"), Json.serialize page)
                    let hero = CharacterId line.Hero
                    let cast =
                        page.Actions
                        |> List.exists (fun action ->
                            action.Actor = hero && (match action.Kind with Cast(SpellId spell, _) -> spell = line.Spell | _ -> false))
                    let slots (world: World) = world.Characters.TryFind hero |> Option.map (fun one -> one.Resources |> Map.filter (fun key _ -> key.StartsWith "spell"))
                    let after = Evolve.fold world (Evolve.pageEvents page)
                    let struck =
                        line.Spared
                        |> List.filter (fun who ->
                            page.Rolls
                            |> List.exists (function
                                | Attacked(_, target, _, _, _, _, _, _) -> target = CharacterId who
                                | Checked(actor, SavingThrow _, _, _, _) -> actor = CharacterId who
                                | _ -> false)
                            || after.Characters[CharacterId who].Life <> world.Characters[CharacterId who].Life
                            || after.Characters[CharacterId who].Hp < world.Characters[CharacterId who].Hp)
                    printfn "== %s %d cast %b struck %A slots %A -> %A" line.Id time cast struck (slots world) (slots after)
                    printfn "   ACTS %A\n   ROLLS %A" (page.Actions |> List.map (fun action -> action.Actor, action.Intent, action.Kind)) page.Rolls
                    printfn "   PAGE %s" page.Narration
                | other -> printfn "== %s %d no page, %.300A" line.Id time other
            with error -> printfn "== %s %d failed, %s" line.Id time error.Message
