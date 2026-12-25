// docs/design/act-end-count.md: where act 1 of each story stopped. No model.
// dotnet build RPGGen.slnx, then: dotnet fsi spikes/act-end-288/count.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private keyText (beat: Beat) = $"%A{beat.Key}"

let private story (name: string) (pages: Page list) =
    let worlds =
        [ for count in 1 .. pages.Length -> Evolve.ofPages (List.truncate count pages) ]

    let turnPage (page: Page) = page.Number > 0 && page.Round.IsNone

    // Act 1's beats as they were last seen (a revision may replace one).
    let beats =
        worlds
        |> List.fold
            (fun (held: Map<string, Beat>) world ->
                match world.Arc with
                | Some arc ->
                    StoryArc.beatsOf 1 arc
                    |> List.fold (fun held beat -> held.Add(keyText beat, beat)) held
                | None -> held)
            Map.empty

    // The pages whose note asked for a beat: what `nextTurn` gave for the world before the page.
    let due =
        [ for before, page in List.zip (List.truncate (pages.Length - 1) worlds) (List.tail pages) do
              if turnPage page then
                  match StoryArc.nextTurn before with
                  | Some beat when beat.Act = 1 -> keyText beat, page.Number
                  | _ -> () ]

    let dueOn (key: string) =
        due |> List.choose (fun (held, page) -> if held = key then Some page else None)

    let inReach =
        List.zip pages worlds
        |> List.tryFind (fun (_, world) -> world.Arc |> Option.exists (StoryArc.turnInReach world 1))
        |> Option.map (fun (page, _) -> page.Number)

    let ended =
        List.last worlds
        |> _.Arc
        |> Option.bind (fun arc -> arc.Acts |> List.tryHead)
        |> Option.bind _.Ended

    let turnPages = pages |> List.filter turnPage |> List.length

    let outside =
        List.zip pages worlds
        |> List.filter (fun (page, world) -> turnPage page && not (StoryArc.isSafe world))
        |> List.length

    let turn =
        beats.Values
        |> Seq.filter (fun beat -> beat.Turn && beat.Lost.IsNone)
        |> Seq.tryLast

    let step =
        match ended, inReach, turn with
        | Some page, _, _ -> $"5 ENDED on page {page}"
        | None, None, _ -> "1 discoveries not made"
        | None, _, None -> "no turning point in the act"
        | None, _, Some turn when turn.Opened.IsNone -> "2 key event not opened (no clue, no push)"
        | None, _, Some turn when (dueOn (keyText turn)).IsEmpty -> "3 opened, never due (party elsewhere)"
        | None, _, Some turn -> $"4 due on pages %A{dueOn (keyText turn)}, not seen"

    printfn "== %s: %s" name step

    printfn
        "   turn pages %d, outside safe places %d; turning point in reach from page %A; final place %A"
        turnPages
        outside
        inReach
        (List.last worlds).PartyLocation

    for key, beat in Map.toList beats do
        printfn
            "   %s %s | opened %A pushed %A due %A reached %A lost %A | %s"
            (if beat.Turn then "TURN" else "node")
            key
            beat.Opened
            beat.Pushed
            (dueOn key)
            beat.Reached
            beat.Lost
            beat.What

for folder in fsi.CommandLineArgs |> Array.skip 1 do
    match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
    | Error error -> printfn "%s: %A" folder error
    | Ok found ->
        for name, seed, pages in found do
            story $"{name} seed {seed}" (List.ofSeq pages)
