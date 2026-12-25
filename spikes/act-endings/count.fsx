// docs/design/act-endings.md: what the three triggers would offer on saved stories. No model.
//   A: a turn page on which Core has the party at the turning point's place (the button would show).
//   B: a page on which the map would let the party set out for it (`Travel.maySetOut`), and whether that is a journey.
//   C: the turning point opened by clues (no push).
// The place is the first place the turning point needs, else the first of its routes (#335). Acts are counted as
// saved: a button that ended act 1 earlier would have changed what came after.
// Usage, from the repo root after `dotnet build RPGGen.slnx`:
//   dotnet fsi spikes/act-endings/count.fsx <fewest turn pages> [packet.md key.tsv]

#load "../refs.fsx"

open System
open System.IO
open System.Text
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let fewest = int args[0]

type Act =
    { Story: string
      Number: int
      /// Turn pages the act was in play on.
      Pages: int
      Ended: bool
      Place: string
      /// The arc's own words (a lead or a route of the act) name the place: a clue to it exists.
      Written: bool
      /// A clue of the notebook that names it was laid, and one was found.
      Laid: bool
      Found: bool
      /// A page written while the party was elsewhere named it.
      Said: bool
      /// Clues the party found while the act was in play, whatever they pointed to.
      AnyFound: bool
      Named: bool
      Made: bool
      Way: bool
      Stood: int option
      /// Pages of the act before the party first stood there.
      StoodAfter: int
      AtStart: bool
      /// Where the party stood when the act began.
      Began: LocationId
      /// The turning point's place is that one.
      Home: bool
      /// The place came from the turning point's needs (else from a route).
      FromNeeds: bool
      /// Why the map did not offer a place next door.
      Barred: string option
      NextDoor: bool
      Offered: bool
      Journey: bool
      Opened: bool
      OpenedByClues: bool
      Reached: bool
      /// The words of the first page with the button: the page before, and that page.
      Words: (string * string * string) option }

let private placeOf (arc: Arc) (beat: Beat) =
    beat.Needs @ (beat.Routes |> List.choose _.Via)
    |> List.tryPick (fun key -> StoryArc.tryCast key arc |> Option.filter _.Kind.IsCastPlace)

/// Whether any ways lead from `from` to `goal`, hidden and locked ones too.
let private leads (world: World) (from: LocationId) (goal: LocationId) =
    let rec walk (seen: Set<LocationId>) (edge: LocationId list) =
        match edge with
        | [] -> false
        | here :: _ when here = goal -> true
        | here :: rest ->
            let next =
                world.Locations.TryFind here
                |> Option.map (fun place -> place.Exits |> List.map _.To)
                |> Option.defaultValue []
                |> List.filter (seen.Contains >> not)

            walk (Set.union seen (Set.ofList next)) (rest @ next)

    walk (Set.singleton from) [ from ]

let private look (story: string) (pages: Page list) : Act list =
    let step (world: World, acts: Map<int, Act>, soFar: Page list) (page: Page) =
        let world = Evolve.fold world (Evolve.pageEvents page)
        let soFar = soFar @ [ page ]

        match world.Arc |> Option.bind StoryArc.current with
        | None -> world, acts, soFar
        | Some act ->
            let arc = world.Arc.Value
            let turn = StoryArc.turnOf act.Number arc

            let held =
                acts.TryFind act.Number
                |> Option.defaultValue
                    { Story = story
                      Number = act.Number
                      Pages = 0
                      Ended = false
                      Place = ""
                      Written = false
                      Laid = false
                      Found = false
                      Said = false
                      AnyFound = false
                      Named = false
                      Made = false
                      Way = false
                      Stood = None
                      StoodAfter = 0
                      AtStart = false
                      Began = world.PartyLocation
                      Home = false
                      FromNeeds = false
                      Barred = None
                      NextDoor = false
                      Offered = false
                      Journey = false
                      Opened = false
                      OpenedByClues = false
                      Reached = false
                      Words = None }

            let turnPage = page.Number > 0 && page.Round.IsNone
            let held = if turnPage then { held with Pages = held.Pages + 1 } else held

            let held =
                match turn with
                | Some turn when turn.Opened.IsSome && not held.Opened ->
                    // Pushed to the party or opened by what they found: a push is written on the same page.
                    let pushed = turn.Pushed.IsSome

                    { held with
                        Opened = true
                        OpenedByClues = not pushed }
                | _ -> held

            let entry = turn |> Option.bind (placeOf arc)

            let held =
                { held with
                    Named = held.Named || entry.IsSome }

            let clues = world.Notebook.Secrets |> List.collect _.Clues

            let held =
                { held with
                    AnyFound = held.AnyFound || (clues |> List.exists (fun clue -> clue.FoundOn = Some page.Number)) }

            let held =
                match entry with
                | None -> held
                | Some entry ->
                    let names (words: string) = PlayersView.named entry.Name words

                    let atIt =
                        match StoryArc.entityOf entry with
                        | Some(Location place) -> world.PartyLocation = place
                        | _ -> false

                    let written =
                        StoryArc.beatsOf act.Number arc
                        |> List.exists (fun beat -> names beat.Lead || beat.Routes |> List.exists (fun route -> names route.Text))

                    { held with
                        Place = entry.Name
                        Written = held.Written || written
                        Laid = held.Laid || (clues |> List.exists (fun clue -> names clue.Text))
                        Found =
                            held.Found
                            || (clues |> List.exists (fun clue -> clue.FoundOn.IsSome && names clue.Text))
                        Said = held.Said || (not atIt && names page.Narration) }

            let there =
                entry
                |> Option.bind (fun entry ->
                    match StoryArc.entityOf entry with
                    | Some(Location place) when world.Locations.ContainsKey place -> Some(place, entry.Name)
                    | _ -> None)

            match there with
            | None -> world, acts.Add(act.Number, held), soFar
            | Some(place, name) ->
                let here = world.PartyLocation

                let held =
                    { held with
                        Made = true
                        Home = place = held.Began
                        FromNeeds =
                            turn
                            |> Option.exists (fun turn ->
                                turn.Needs
                                |> List.exists (fun key ->
                                    StoryArc.tryCast key arc |> Option.exists _.Kind.IsCastPlace))
                        Way = held.Way || leads world here place
                        NextDoor =
                            held.NextDoor
                            || (world.Locations[here].Exits |> List.exists (fun way -> way.To = place)) }

                let held =
                    if here = place && turnPage && world.Combat.IsNone && held.Stood.IsNone then
                        let before =
                            match List.rev soFar with
                            | _ :: last :: _ -> last.Narration
                            | _ -> ""

                        { held with
                            Stood = Some page.Number
                            StoodAfter = held.Pages
                            AtStart = held.Pages <= 1
                            Words = Some(name, before, page.Narration) }
                    else
                        held

                // The map's button, as `Pipeline.journeyOf` has it.
                let held =
                    if held.Journey || here = place then
                        held
                    else
                        let seen = PlayersView.seen soFar "" world
                        let visited = soFar |> Seq.collect _.Events |> Evolve.visited

                        match Travel.maySetOut seen visited place with
                        | Error bar -> if held.NextDoor then { held with Barred = Some(string bar) } else held
                        | Ok() ->
                            { held with
                                Offered = true
                                Journey = (Road.alone soFar world place).IsSome }

                world, acts.Add(act.Number, held), soFar

    let _, acts, _ = pages |> List.fold step (Evolve.empty, Map.empty, [])
    let world = Evolve.ofPages pages

    [ for KeyValue(number, act) in acts do
          let arc = world.Arc.Value
          let ended = StoryArc.tryAct number arc |> Option.exists _.Ended.IsSome

          let reached =
              StoryArc.beatsOf number arc
              |> List.exists (fun beat -> beat.Turn && beat.Reached.IsSome)

          yield
              { act with
                  Ended = ended
                  Reached = reached } ]

let mutable private failed = 0

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let file = Path.Combine(folder, "pages.jsonl")

          // The runs of #335 and #336 forced arrivals on stories.
          if File.Exists file && not (folder.Contains "-335-") && not (folder.Contains "-336-") then
              match Images.readSet file with
              | Error _ -> failed <- failed + 1
              | Ok found ->
                  for name, seed, pages in found do
                      let pages = List.ofSeq pages

                      let turns =
                          pages |> List.filter (fun page -> page.Number > 0 && page.Round.IsNone) |> List.length

                      if turns >= fewest && not (name.StartsWith "foe-") && (Evolve.ofPages pages).Arc.IsSome then
                          // The same story saved by several runs is counted once.
                          let words = pages |> List.map _.Narration |> String.concat "\n"
                          yield words, ($"{Path.GetFileName folder}/{name}/{seed}", pages) ]
    |> List.distinctBy fst
    |> List.map snd

let acts = stories |> List.collect (fun (story, pages) -> look story pages)

let private share (list: Act list) (test: Act -> bool) =
    let count = list |> List.filter test |> List.length
    $"{count} of {list.Length} ({100.0 * float count / float (max 1 list.Length):F0}%%)"

let private report (title: string) (list: Act list) =
    printfn "\n== %s: %d acts" title list.Length
    printfn "ended as saved (today): %s" (share list _.Ended)
    printfn "A the button shows: %s" (share list _.Stood.IsSome)
    printfn "  of those, on the act's first turn page: %s" (share (list |> List.filter _.Stood.IsSome) _.AtStart)

    let waits =
        list |> List.filter _.Stood.IsSome |> List.map _.StoodAfter |> List.sort

    if not waits.IsEmpty then
        printfn "  turn pages of the act to the first button: median %d, p90 %d" waits[waits.Length / 2] waits[waits.Length * 9 / 10]

    printfn "B the map offers it: %s" (share list _.Offered)
    printfn "  and it is a journey at least once: %s" (share list _.Journey)
    printfn "A or B: %s" (share list (fun act -> act.Stood.IsSome || act.Offered))
    printfn "B where A never shows: %s" (share list (fun act -> act.Offered && act.Stood.IsNone))
    printfn "C opened by clues: %s; opened at all (a push too): %s" (share list _.OpenedByClues) (share list _.Opened)

    let made = list |> List.filter _.Made
    printfn "the turning point's place is where the act began: %s" (share made _.Home)
    printfn "  place taken from the needs, not a route: %s" (share made _.FromNeeds)
    printfn "A where the place is not where the act began: %s" (share list (fun act -> act.Stood.IsSome && not act.Home))
    printfn "B likewise: %s" (share list (fun act -> act.Offered && not act.Home))
    printfn "A or B likewise: %s" (share list (fun act -> (act.Stood.IsSome || act.Offered) && not act.Home))
    printfn "why the map did not offer a place next door: %A" (list |> List.filter (fun act -> act.Stood.IsNone && not act.Offered) |> List.choose _.Barred |> List.countBy id)

    let never = list |> List.filter (fun act -> act.Stood.IsNone && not act.Offered)
    printfn "neither A nor B: %s" (share list (fun act -> act.Stood.IsNone && not act.Offered))
    printfn "  names no place: %s" (share never (fun act -> not act.Named))
    printfn "  place never made: %s" (share never (fun act -> act.Named && not act.Made))
    printfn "  made, no way there: %s" (share never (fun act -> act.Made && not act.Way))
    printfn "  a way, never next door: %s" (share never (fun act -> act.Made && act.Way && not act.NextDoor))
    printfn "  next door, the map still did not offer it: %s" (share never (fun act -> act.Made && act.NextDoor))

printfn "stories %d, run files that did not load %d" stories.Length failed
report "every act" acts
report "act 1" (acts |> List.filter (fun act -> act.Number = 1))
report "acts in play for 8 turn pages or more" (acts |> List.filter (fun act -> act.Pages >= 8))

// Did anything point the party there? For the acts where the place is not where they began (or was never made).
let private away = acts |> List.filter (fun act -> act.Named && not act.Home)

let private clues (title: string) (list: Act list) =
    printfn "\n== %s: %d acts" title list.Length
    printfn "the arc's words point to the place (a lead or route names it): %s" (share list _.Written)
    printfn "a clue naming it was laid: %s; found: %s" (share list _.Laid) (share list _.Found)
    printfn "any clue found at all: %s" (share list _.AnyFound)
    printfn "a page written elsewhere named it: %s" (share list _.Said)
    printfn "a found clue or a page pointed there: %s" (share list (fun act -> act.Found || act.Said))
    printfn "nothing did: %s" (share list (fun act -> not (act.Found || act.Said)))

clues "place away from the start" away
clues "away, and the party came" (away |> List.filter _.Stood.IsSome)
clues "away, and they never came" (away |> List.filter _.Stood.IsNone)
clues "away, never came, and a page or clue did not offer the map either" (away |> List.filter (fun act -> act.Stood.IsNone && not act.Offered))

if args.Length > 1 then
    File.WriteAllLines(
        "spikes/act-endings/per-act.tsv",
        [ yield "story\tact\tplace\thome\tmade\tbutton\tmap\tarcPoints\tclueLaid\tclueFound\tpageSaid"
          for act in acts ->
              sprintf "%s\t%d\t%s\t%b\t%b\t%b\t%b\t%b\t%b\t%b\t%b" act.Story act.Number act.Place act.Home act.Made act.Stood.IsSome act.Offered act.Written act.Laid act.Found act.Said ]
    )

// The readers' packet: 40 first button pages, one a story, in an order fixed by the seed.
match args |> Array.tryItem 1, args |> Array.tryItem 2 with
| Some packet, Some key ->
    let random = Random 339

    let chosen =
        acts
        |> List.filter (fun act -> act.Words.IsSome)
        |> List.sortBy (fun _ -> random.Next())
        |> List.distinctBy (fun act -> let _, _, page = act.Words.Value in page)
        |> List.distinctBy _.Story
        // Half where the place is where the act began, half where the party had to come to it.
        |> List.groupBy _.Home
        |> List.collect (fun (_, group) -> List.truncate 20 group)
        |> List.sortBy (fun _ -> random.Next())

    let text = StringBuilder()

    for index, act in List.indexed chosen do
        let place, before, page = act.Words.Value

        text.AppendLine(sprintf "## Case %d\nPLACE: %s\nTHE PAGE BEFORE:\n%s\nTHE PAGE:\n%s\n" index place before page)
        |> ignore

    File.WriteAllText(packet, string text)

    File.WriteAllLines(
        key,
        [ for index, act in List.indexed chosen -> sprintf "%d\t%s\tact %d\tfirst-page %b\thome %b" index act.Story act.Number act.AtStart act.Home ]
    )
| _ -> ()
