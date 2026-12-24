/// The page's shot line, written after its words (#371, #372, docs/design/picture-moment.md): one short call, its typed
/// answer joined into the line by code (`ShotLine.shot`). A page never fails for it.
module RPGGen.Engine.ShotStep

open System
open System.Diagnostics
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine.Shared

/// Who someone is, as a page may call them ("the dwarf", "the ranger"): what a picture's prompt says of them too
/// (`Illustrate.lead`), and a hero's class. Never that they are down: only the page tells that. Told "unconscious", the model wrote "Hilde
/// lies unconscious" for a page that did not say so.
let private callings (seen: World) (character: Character) =
    Option.toList (Illustrate.lead character)
    @ (if List.contains character.Id seen.Party then Option.toList character.Class else [])

/// Words of a calling that fit half the world.
let private anyone = [ "man"; "woman"; "person"; "boy"; "girl"; "child"; "grown"; "male"; "female" ]

/// Words a page has for someone who is down and whom it does not name ("her fallen companion").
let private fallen =
    Regex(@"\b(fallen|companions?|friends?|unconscious|senseless|motionless|lifeless|prone)\b", RegexOptions.IgnoreCase)

/// The people a line may hold, the party first: of those the players can see in `seen` (PlayersView.worldWith), the party,
/// whoever is in the fight, and anyone else only if the page's words name them. The model put a bystander whom the page
/// leaves out, and a watcher it only hints at, into the picture. Someone unconscious or dead whom the page passes over is
/// left out too: it names them, calls them "the ranger", or speaks of someone fallen.
let people (seen: World) (narration: string) =
    let fighting = seen.Combat |> Option.map (_.Order >> List.map _.Id) |> Option.defaultValue []

    // "The bandits close in" names the Knife Bandit.
    let several (character: Character) =
        Cues.hasWord ((character.Name.Split ' ' |> Array.last).ToLowerInvariant() + "s") (narration.ToLowerInvariant())

    let named character = Illustrate.namedInShot narration character || several character

    // "the dwarf", "the ranger", but not "the woman": that may be anyone.
    let called character =
        callings seen character
        |> List.collect (Cues.words >> Set.toList)
        |> List.filter (fun word -> word.Length > 2 && not (List.contains word anyone))
        |> List.exists (fun word -> Cues.hasWord $"the {word}" (narration.ToLowerInvariant()))

    let shown =
        PlayersView.present seen
        |> List.filter (fun character -> List.contains character.Id (seen.Party @ fighting) || named character)

    let isTold (character: Character) =
        character.Life.IsAlive || named character || called character || fallen.IsMatch narration

    // Both heroes down, and the page says "they": all of them.
    (match List.filter isTold shown with
     | [] -> shown
     | told -> told)
    |> List.sortBy (fun character ->
        seen.Party |> List.tryFindIndex ((=) character.Id) |> Option.defaultValue Int32.MaxValue)

/// The answer's schema: these people, and every distance but the last page's.
let schema (people: Character list) (last: string option) =
    let offered = ShotLine.offered last

    let barred =
        ShotLine.distances
        |> List.filter (fun distance -> not (List.contains distance offered))
        |> List.map (fun distance -> typeof<ShotLine.Distance>, string distance)

    Schema.forTypeHiding<ShotLine.Draft>
        barred
        { Schema.Ids.Empty with
            Characters = people |> List.map (_.Id >> Id.character) }
    |> Schema.capTopList "Others" (ShotLine.maxPeople - 1)

/// The shot of a page from its words, with the call's seconds. `seen`: the world as the players see it once the page is
/// read. `last`: the page before's line. Error when there is no usable answer.
let write (engine: Engine) (seen: World) (narration: string) (last: string option) (ct: CancellationToken) =
    task {
        let clock = Stopwatch.StartNew()

        match people seen narration with
        | [] -> return Error "nobody to draw", 0.0
        | here ->
            use span = Telemetry.span "shot"
            let place = World.tryLocation seen.PartyLocation seen |> Option.map _.Name

            let! answer, _ =
                tryJson<ShotLine.Draft>
                    engine.ShotWriter
                    "Shot"
                    (schema here last)
                    (ShotPrompts.user narration place (here |> List.map (fun person -> person, callings seen person)))
                    ct

            let shot = answer |> Result.bind (ShotLine.shot here)

            match shot with
            | Ok shot -> span.Tag("rpggen.shot", shot.Shot)
            | Error error -> span.Fail(firstLine error)

            return shot, Math.Round(clock.Elapsed.TotalSeconds, 2)
    }
