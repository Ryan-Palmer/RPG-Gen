// #469's play run (docs/design/act-journey-play.md): test players who see only what the pages and the map show them,
// and the marks code reads from their logs. dotnet build RPGGen.slnx, then:
//   dotnet fsi spikes/act-journey/play.fsx play <worlds.json> <id> follow|wander <folder>   (needs Gemma; one story)
//   dotnet fsi spikes/act-journey/play.fsx score <folder>                                   (no model)
#load "../refs.fsx"
#load "openings.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Openings

let private args = fsi.CommandLineArgs |> Array.skip 1

let private followPrompt, wanderPrompt =
    let common =
        """You play the party in a D&D storybook game: you write what the party does next, as a reader would type it.
You see only what the players know. Write one or two short sentences in plain words, naming who acts when it
matters. Say only what the party tries; never say how it turns out and never describe the world.
To set off for a place that the map says you can set out for, answer exactly: GO: <its name>"""

    $"{common}\nGo after what the story has pointed you to: follow up what you have been told, and go where it says.",
    $"{common}\nExplore as you like: follow your own curiosity, poke at things and wander; leave the quest alone."

/// What the bot sees: the player-bot's view (latest page, journal, people) and the map as the players have it.
let private view (pages: Page list) =
    let places =
        (Chart.ofPages pages (Evolve.ofPages pages)).Places
        |> List.filter (fun place -> place.Kind.IsSome || place.MaySetOut)
        |> List.map (fun place ->
            let notes =
                [ if place.Here then "you are here"
                  if not place.Pages.IsEmpty then "been there"
                  if place.MaySetOut then "you can set out" ]

            let told = String.Join(", ", notes)
            $"- {place.Name} ({told})")

    Runner.playersView pages
    + "\n\nTHE MAP:\n"
    + String.Join("\n", places)
    + "\n\nWhat does the party do now?"

/// The bot's answer as the page would send it: GO: a place the map offers presses its button, else the words.
let private sent (pages: Page list) (answer: string) : Shared.PlayerTurn =
    let offered =
        (Chart.ofPages pages (Evolve.ofPages pages)).Places
        |> List.filter _.MaySetOut

    let wanted =
        if answer.StartsWith("GO:", StringComparison.OrdinalIgnoreCase) then
            let name = answer.Substring(3).Trim().TrimEnd('.')
            offered |> List.tryFind (fun place -> String.Equals(place.Name, name, StringComparison.OrdinalIgnoreCase))
        else
            None

    match wanted with
    | Some place ->
        { Shared.PlayerTurn.first $"We go to {place.Name}." with
            Toward = Some place.Id }
    | None -> Shared.PlayerTurn.first answer

let private actOneOver (pages: Page list) =
    (Evolve.ofPages pages).Arc
    |> Option.exists (fun arc -> arc.Acts |> List.tryHead |> Option.exists _.Ended.IsSome)

let private play (worlds: string) (id: string) (kind: string) (folder: string) =
    task {
        let opening =
            JsonDocument.Parse(File.ReadAllText worlds).RootElement.EnumerateArray()
            |> Seq.map written
            |> Seq.find (fun (held, _) -> held = id)
            |> snd

        use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)

        let engine =
            { Shared.create http Llm.defaults with
                Notebook = true }

        let telling: Runner.Telling =
            { Engine = engine
              Header =
                { LogVersion = Store.currentLogVersion
                  Id = id
                  Title = opening.Bible.Title
                  Seed = Rng.scenarioSeed id 1
                  Created = DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }
              Log = fun page line -> printfn "%s p%d %s" id page line }

        let bot =
            Llm.agent
                (Llm.chatClient engine.Http engine.Settings)
                "playerbot"
                (if kind = "follow" then followPrompt else wanderPrompt)
                0.9f

        let file = Path.Combine(folder, $"{id}-{kind}.json")
        let save (pages: Page list) = File.WriteAllText(file, Json.serialize pages)
        let limit = if kind = "follow" then 20 else 12

        match! Pipeline.opening engine opening ignore CancellationToken.None with
        | Error error -> printfn "%s OPENING FAILED: %s" id error
        | Ok first ->
            let! begun = Runner.plotted telling [ first ]
            let mutable pages = begun
            let mutable failures = 0
            save pages

            // A spike: the story stops at its limit, after three failures, or for a follower when act 1 ends.
            while pages.Length <= limit && failures < 3 && not (kind = "follow" && actOneOver pages) do
                let! move, _, _ =
                    Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove (view pages) CancellationToken.None

                match move with
                | Ok move when move.Input.Trim() <> "" ->
                    match! Runner.playTurn telling pages (sent pages (move.Input.Trim())) with
                    | Ok next, _ ->
                        pages <- next
                        save pages
                    | Error error, _ ->
                        printfn "%s TURN FAILED: %s" id error
                        failures <- failures + 1
                | _ -> failures <- failures + 1
    }

/// One story's facts, read from its pages.
let private score (file: string) =
    let pages =
        match Json.deserialize<Page list> (File.ReadAllText file) with
        | Ok pages -> pages
        | Error error -> failwith $"{file}: {error}"

    let worlds = [ for n in 1 .. pages.Length -> Evolve.ofPages (List.truncate n pages) ]
    let last = List.last worlds

    let turn =
        last.Arc
        |> Option.bind (fun arc -> arc.Beats |> List.tryFind (fun beat -> beat.Turn && beat.Act = 1))

    let turnIn (world: World) =
        world.Arc
        |> Option.bind (fun arc -> arc.Beats |> List.tryFind (fun beat -> beat.Turn && beat.Act = 1))

    let firstPage (holds: World -> bool) = worlds |> List.tryFindIndex holds

    let told =
        firstPage (turnIn >> Option.exists _.Reached.IsSome)

    let atPlace (world: World) =
        turnIn world
        |> Option.bind (fun beat -> StoryArc.waitsAt world beat)
        |> Option.map (fun place -> place = world.PartyLocation)

    let gate = worlds |> List.map (fun world -> (StoryArc.atGate world).IsSome)

    let actEnd =
        firstPage (fun world ->
            world.Arc
            |> Option.exists (fun arc -> arc.Acts |> List.tryHead |> Option.exists _.Ended.IsSome))

    let filled =
        [ for n in 1 .. pages.Length - 1 do
              let before, after = worlds[n - 1], worlds[n]

              if (StoryArc.atGate before).IsSome then "outside"
              elif told = Some n then "turn"
              elif before.PartyLocation <> after.PartyLocation && pages[n].Input.StartsWith "We go" then "road"
              else "other" ]
        |> List.countBy id

    let goalName =
        turn
        |> Option.bind (fun beat -> beat.Goal)
        |> Option.bind (fun goal -> last.Arc |> Option.bind (fun arc -> StoryArc.tryCast goal.Place arc))
        |> Option.map _.Name

    let early =
        match goalName with
        | Some name ->
            pages
            |> List.truncate 2
            |> List.filter (fun page -> page.Narration.Contains(name, StringComparison.OrdinalIgnoreCase))
            |> List.map _.Number
        | None -> []

    printfn "%s: pages %d, place %A, turn told %A (at the place %A), act 1 over %A" (Path.GetFileNameWithoutExtension file) (pages.Length - 1) goalName told (told |> Option.bind (fun n -> atPlace worlds[n])) actEnd
    printfn "  pages barred outside %d, ends barred %b; filled %A; named on page %A" (gate |> List.filter id |> List.length) (List.last gate) filled early

    printfn
        "  act 1 open %b, turn pushed %b, barrier: %s"
        actEnd.IsNone
        (turn |> Option.exists _.Pushed.IsSome)
        (turn |> Option.bind _.Goal |> Option.map _.Barrier |> Option.defaultValue "none")

    // P4's leads (#486): whoever can still tell of the act's place is alive, or is a thing or place.
    match Map.tryFind 1 last.Leads with
    | Some lead ->
        let left =
            lead.Pointers
            |> List.filter (fun pointer ->
                match pointer.Holder with
                | EntityRef.Character id ->
                    World.tryCharacter id last |> Option.exists (fun character -> character.Life <> Dead)
                | EntityRef.Item id -> (World.tryItem id last).IsSome
                | _ -> true)

        printfn "  leads left %d of %d" left.Length lead.Pointers.Length
    | None -> printfn "  no lead laid"

    for n in 1 .. pages.Length - 1 do
        if (StoryArc.atGate worlds[n - 1]).IsSome then
            let entered =
                pages[n].Arced
                |> Option.defaultValue []
                |> List.exists (fun event ->
                    match event with
                    | GoalEntered _ -> true
                    | _ -> false)

            printfn "  [gate p%d, code says tried: %b] %s\n    %s" n entered pages[n].Input pages[n].Narration

match args with
| [| "play"; worlds; id; kind; folder |] ->
    Directory.CreateDirectory folder |> ignore
    (play worlds id kind folder).GetAwaiter().GetResult()
| [| "score"; folder |] ->
    for file in Directory.GetFiles(folder, "*.json") |> Array.sort do
        score file
| _ -> failwith "play <worlds.json> <id> follow|wander <folder> | score <folder>"
