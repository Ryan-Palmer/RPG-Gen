// #442, check 4 again: the last set of 20 fight openings. Code alone picks it, by the rule in `fits`.
//   bash spikes/harmless-clubs-429/build.sh <build> ../own-things-442/fair.fsx draw <runs> <since> <before> <fair.tsv>   no model
//   ... fair.fsx play <runs> <fair.tsv> <out.jsonl>                                                    NEEDS THE GPU (eval mode)
//   ... fair.fsx score <out.jsonl>                                                                     no model
// The rule: every saved page of runs in [since, before) and every commoner on it is a place where a fight could open.
// It fits when all of these hold:
//   1. the story is whole up to there and not ended, no fight is on, the person is present, alive, in sight and not in the
//      party, and nobody else there has their name;
//   2. the new build, with the old Clubs taken out of the state, gives this person a thing, not bare hands;
//   3. no earlier page (its words, its summary, the player's line, the actions) says "club" or "cudgel", or the thing's name
//      or its last word, and nor does the new line; and nobody there has a club or cudgel in their look, description or
//      concept, or among their things (an earlier page wrote it there, and mark 1 could not fail on such a page);
//   4. the line is "<member> attacks <person> with the <weapon>.", by the first member who can act and holds a weapon, and
//      Core starts a fight with this person from that action.
// The order is by the SHA-256 of "442-fair" and the place. The first 20 are taken, one for each name and one for each story.
#load "../harmless-clubs-429/people.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skipWhile (fun arg -> not (arg.EndsWith "fair.fsx")) |> Array.tail

let order (text: string) =
    System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("442-fair" + text)) |> Convert.ToHexString

/// The old build's Club, taken out of the pages with its events, so that people are as the new build makes them.
let withoutClubs (pages: Page list) =
    let gone =
        pages
        |> List.collect _.Events
        |> List.choose (function
            | ItemCreated item when item.Name = "Club" && item.Description = "" -> Some item.Id
            | _ -> None)
        |> Set.ofList

    pages
    |> List.map (fun page ->
        { page with
            Events =
                page.Events
                |> List.filter (function
                    | ItemCreated item -> not (gone.Contains item.Id)
                    | Equipped(_, id)
                    | Unequipped(_, id)
                    | ItemTransferred(id, _)
                    | ItemDestroyed(id, _) -> not (gone.Contains id)
                    | _ -> true) })

let says (words: string) (text: string) = Regex.IsMatch(text, $@"\b({words})s?\b", RegexOptions.IgnoreCase)

/// A thing's name as words, and its last word: "Boat Hook", "hook"; "fenn-dagger", "dagger".
let lastWord (thing: string) = (thing.Replace('-', ' ').Trim().Split ' ' |> Array.last).TrimEnd 's'

let told (page: Page) =
    [ page.Narration; page.Summary; page.Input ] @ (page.Actions |> List.map _.Intent) |> String.concat "\n"

let thingOf (world: World) (person: Character) =
    match Arms.choose world person with
    | OwnThing.BareHands, _ -> None
    | OwnThing.Thing _, Some made -> Some made.Name
    | OwnThing.Thing id, None -> Some world.Items[id].Name

let attack (world: World) (person: Character) =
    world.Party
    |> List.choose world.Characters.TryFind
    |> List.filter (fun one -> one.Location = world.PartyLocation && Sheet.canAct one)
    |> List.tryPick (fun one ->
        World.itemsHeldBy one.Id world
        |> List.filter (fun item -> item.Kind.IsWeapon && one.Equipped.Contains item.Id && not (item.Tags.Contains "destroyed"))
        |> List.sortBy _.Id
        |> List.tryHead
        |> Option.map (fun weapon ->
            let line = $"{one.Name} attacks {person.Name} with the {weapon.Name.ToLowerInvariant()}."
            line, { Actor = one.Id; Intent = line; Kind = Attack(person.Id, Some weapon.Id) }))

let fits key number (earlier: Page list) (world: World) (person: Character) =
    let here = World.present world

    if
        world.Combat.IsSome
        || person.StatBlock <> Some "commoner"
        || person.Kind <> NonPlayer
        || person.Life <> Alive
        || person.Tags.Contains "hidden"
        || (here |> List.filter (fun one -> one.Name = person.Name)).Length <> 1
    then
        None
    else
        match thingOf world person, attack world person with
        | Some thing, Some(line, action) ->
            let words = $"clubs?|cudgels?|{Regex.Escape(lastWord thing)}"

            let starts =
                Combat.partyAttacks (Rng.scenarioSeed key 1) number world [ action ]
                |> Combat.startingFoes world
                |> List.exists (fun (id, _) -> id = person.Id)

            let clubHere =
                here
                |> List.exists (fun one ->
                    says "club|cudgel" $"{one.Visual}\n{one.Description}\n{one.Concept}"
                    || World.itemsHeldBy one.Id world |> List.exists (fun item -> says "club|cudgel" $"{item.Name}\n{item.Description}"))

            if starts && not clubHere && not (says words line) && earlier |> List.forall (told >> says words >> not) then
                Some(thing, line)
            else
                None
        | _ -> None

let keyOf (run, scenario, seed, number, who) = $"{run}/{scenario}/{seed}/{number}/{who}"

match List.ofArray args with
| [ "draw"; runs; since; before; out ] ->
    let found =
        [ for folder in Directory.GetDirectories runs |> Array.sort do
              let run = Path.GetFileName folder

              if run >= since && run < before then
                  for story in People.readRun runs run do
                      let whole =
                          story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd |> withoutClubs

                      let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      for number in 1 .. whole.Length do
                          let earlier, world = List.take number whole, worlds[number]

                          if Metrics.endOf earlier = None then
                              for person in World.present world do
                                  let place = run, story.Scenario, story.Seed, number, Id.character person.Id

                                  match fits (keyOf place) number earlier world person with
                                  | Some(thing, line) -> place, person.Name, thing, line
                                  | None -> () ]

    let taken =
        found
        |> List.sortBy (fun (place, _, _, _) -> order (keyOf place))
        |> List.distinctBy (fun (_, name, _, _) -> name)
        |> List.distinctBy (fun ((run, scenario, seed, _, _), _, _, _) -> run, scenario, seed)
        |> List.truncate 20

    printfn "%d places fit, %d names, %d taken" found.Length (found |> List.distinctBy (fun (_, name, _, _) -> name)).Length taken.Length

    File.WriteAllLines(
        out,
        [ for (run, scenario, seed, number, who), name, thing, line in taken ->
              $"{run}\t{scenario}\t{seed}\t{number}\t{who}\t{name}\t{thing}\t{line}" ]
    )
| [ "play"; runs; places; out ] ->
    let http = Cassette.httpClient Cassette.Live
    let engine = Shared.create http Llm.defaults
    let mode = (ModelGuard.detect "before the replay").Result

    for row in File.ReadAllLines places |> Array.map _.Split('\t') do
        let run, scenario, seed, number, who, thing, line = row[0], row[1], int row[2], int row[3], row[4], row[6], row[7]
        let story = People.readRun runs run |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
        let earlier = story.Pages |> List.take number |> withoutClubs
        let key = keyOf (run, scenario, seed, number, who)

        let header: StoryHeader =
            { LogVersion = Store.currentLogVersion
              Id = key
              Title = "A tale"
              Seed = Rng.scenarioSeed key 1
              Created = DateTimeOffset.UnixEpoch
              Parent = None
              Style = None
              Difficulty = None
              Follows = None }

        let clock = Diagnostics.Stopwatch.StartNew()

        let played =
            try
                (Pipeline.turn engine header earlier line ignore CancellationToken.None).Result
            with error ->
                Error error.Message

        let written =
            match played with
            | Error error -> {| Key = key; Line = line; Thing = thing; Error = error; Fight = false; Took = []; Narration = "" |}
            | Ok page ->
                let after = Evolve.fold (Evolve.ofPages earlier) page.Events

                {| Key = key
                   Line = line
                   Thing = thing
                   Error = ""
                   Fight = page.Events |> List.exists _.IsFightBegan
                   Took =
                    page.Events
                    |> List.choose (function
                        | TookUp(one, OwnThing.Thing id) -> Some(after.Characters[one].Name, after.Items[id].Name)
                        | TookUp(one, OwnThing.BareHands) -> Some(after.Characters[one].Name, "Bare Hands")
                        | _ -> None)
                   Narration = page.Narration |}

        File.AppendAllText(out, Json.serialize written + "\n")
        printfn "%s %.1f s %s" key clock.Elapsed.TotalSeconds written.Error

    printfn "done %A" mode
| [ "score"; played ] ->
    // Mark 1: a page that says "club" or "cudgel" while nobody there took up a Club is counted, and read. Mark 2: the page
    // says the thing's last word, however the fight went; a page with no fight, or an error, does not name it.
    let rows =
        [ for text in File.ReadAllLines played do
              use row = System.Text.Json.JsonDocument.Parse text
              let get (name: string) = row.RootElement.GetProperty name
              let narration = (get "Narration").GetString()
              let thing = (get "Thing").GetString()
              let fight = (get "Fight").GetBoolean()
              let club = says "club|cudgel" narration && not (says "club|cudgel" ((get "Took").GetRawText()))
              let named = fight && says (Regex.Escape(lastWord thing)) narration
              printfn "%s | %s | fight %b | named %b | stray club %b" ((get "Key").GetString()) thing fight named club
              fight, named, club ]

    let count pick = rows |> List.filter pick |> List.length

    printfn
        "%d pages: %d fights, mark 1 stray clubs %d (limit 0), mark 2 named %d (at least 15)"
        rows.Length
        (count (fun (fight, _, _) -> fight))
        (count (fun (_, _, club) -> club))
        (count (fun (_, named, _) -> named))
| _ -> printfn "see the top of this file"
