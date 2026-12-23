// #286 and idea 1 of dm-guides.md, offline (no model): stand-offs. A stand-off is a run of turn pages in a row that begin
// with a living, standing Hostile creature in the party's place, a hero standing and no fight on, and on which no fight
// begins. Usage: dotnet fsi spikes/dangers-286/standoffs.fsx <fewest turn pages> [<out.tsv>]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = int fsi.CommandLineArgs[1]

type StandOff =
    { Story: string
      First: int
      Length: int
      Foes: Character list
      Xp: int
      Low: int
      High: int
      /// A foe is one of the arc's people.
      Arc: bool
      Safe: bool
      /// Pages whose words name a foe.
      Named: int
      FightNext: bool
      /// The page the shared rule would strike on if the first page naming a foe is a threat (an upper bound).
      Strike: int option
      Told: string }

let read story (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    let steps = List.zip (List.truncate pages.Length worlds) pages

    let standing (world: World) =
        world.Party |> List.exists (fun id -> world.Characters[id].Life = Alive)

    let begins (page: Page) = page.Events |> List.exists _.IsFightBegan

    let still (world: World, page: Page) =
        page.Number > 0
        && page.Round.IsNone
        && world.Combat.IsNone
        && standing world
        && not (begins page)
        && not (Encounter.foesAt world world.PartyLocation).IsEmpty

    let runs =
        (steps, [])
        ||> List.foldBack (fun step runs ->
            match still step, runs with
            | true, (true, run) :: rest -> (true, step :: run) :: rest
            | true, _ -> (true, [ step ]) :: runs
            | false, _ -> (false, [ step ]) :: runs)

    // Any longer word of the name, in any case: pages say "the wounded smuggler" for Smuggler (PlayersView.named, which
    // wants the name's own capitals, missed 113 of 189 stand-offs of 3 pages or more).
    let names (foes: Character list) (page: Page) =
        let text = $"{page.Narration} {page.Summary}".ToLowerInvariant()

        foes
        |> List.exists (fun foe ->
            foe.Name.ToLowerInvariant().Split ' '
            |> Array.exists (fun word -> word.Length > 3 && text.Contains word))

    let won (world: World) (page: Page) =
        page.Rolls
        |> List.exists (function
            | Checked(who, _, _, _, success)
            | Contested(who, _, _, _, success) -> success && List.contains who world.Party
            | _ -> false)

    [ for index, (isRun, run) in List.indexed runs do
          if isRun then
              let world, first = run.Head
              let foes = Encounter.foesAt world world.PartyLocation

              let bound =
                  world.Arc
                  |> Option.map (fun arc -> arc.Cast |> List.choose StoryArc.entityOf |> Set.ofList)
                  |> Option.defaultValue Set.empty

              let warned = run |> List.tryFindIndex (fun (_, page) -> names foes page)

              let strike =
                  warned
                  |> Option.bind (fun at ->
                      run
                      |> List.skip (min run.Length (at + 2))
                      |> List.tryFind (fun (now, page) ->
                          not (now.Party |> List.exists (fun id -> now.Characters[id].Life = Down)) && not (won now page)))
                  |> Option.map (fun (_, page) -> page.Number)

              { Story = story
                First = first.Number
                Length = run.Length
                Foes = foes
                Xp = foes |> List.sumBy Encounter.xp
                Low = Encounter.budget Low world
                High = Encounter.budget High world
                Arc = foes |> List.exists (fun foe -> bound.Contains(EntityRef.Character foe.Id))
                Safe = StoryArc.isSafe world
                Named = run |> List.filter (fun (_, page) -> names foes page) |> List.length
                FightNext = runs |> List.tryItem (index + 1) |> Option.exists (fun (_, next) -> next |> List.exists (snd >> begins))
                Strike = strike
                Told = run |> List.truncate 3 |> List.map (fun (_, page) -> page.Summary) |> String.concat " / " } ]

let all =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun folder -> File.Exists(Path.Combine(folder, "pages.jsonl")) && not (folder.Contains "-223-" || folder.Contains "crashed"))
    |> Array.Parallel.collect (fun folder ->
        match Images.readSet (Path.Combine(folder, "pages.jsonl")) with
        | Error _ -> [||]
        | Ok set ->
            [| for name, seed, pages in set do
                   // Stories played with a notebook only, as in play.
                   if pages.Length > fewest && pages |> List.exists _.Plotted.IsSome then
                       yield read $"{Path.GetFileName folder}/{name}-s{seed}" pages |])
    |> Array.toList

let offs = List.concat all
let count test = offs |> List.filter test |> List.length
printfn "%d stories of %d+ turn pages, %d with a stand-off; %d stand-offs, %d pages" all.Length fewest (all |> List.filter (_.IsEmpty >> not) |> List.length) offs.Length (offs |> List.sumBy _.Length)
printfn "length 1: %d, 2: %d, 3-5: %d, 6-9: %d, 10+: %d" (count (fun o -> o.Length = 1)) (count (fun o -> o.Length = 2)) (count (fun o -> o.Length >= 3 && o.Length <= 5)) (count (fun o -> o.Length >= 6 && o.Length <= 9)) (count (fun o -> o.Length >= 10))

for label, group in [ "all", offs; "3 pages or more", offs |> List.filter (fun o -> o.Length >= 3) ] do
    let count test = group |> List.filter test |> List.length
    printfn "%s (%d): ended by a fight %d; never named %d; safe place %d; an arc person %d; one foe %d" label group.Length (count _.FightNext) (count (fun o -> o.Named = 0)) (count _.Safe) (count _.Arc) (count (fun o -> o.Foes.Length = 1))
    printfn "   XP: to half Low %d; to Low %d; to High %d; over %d" (count (fun o -> o.Xp <= o.Low / 2)) (count (fun o -> o.Xp > o.Low / 2 && o.Xp <= o.Low)) (count (fun o -> o.Xp > o.Low && o.Xp <= o.High)) (count (fun o -> o.Xp > o.High))
    let may (o: StandOff) = o.Strike.IsSome && not o.Safe
    printfn "   would strike, unsafe place: %d; and no arc person: %d; and XP to half Low %d, to Low %d" (count may) (count (fun o -> may o && not o.Arc)) (count (fun o -> may o && not o.Arc && o.Xp <= o.Low / 2)) (count (fun o -> may o && not o.Arc && o.Xp <= o.Low))

// Fresh stand-offs for a labelled set: one each from different stories, so no two are near copies.
let recent = offs |> List.filter (fun o -> o.Story.CompareTo "20261218" > 0 && o.Length >= 2 && o.Named > 0 && not o.Safe && not o.Arc)
printfn "since 18 Dec: %d stand-offs of 2+ pages that a page tells of, no arc person, in %d stories; %d would strike" recent.Length (recent |> List.distinctBy _.Story |> List.length) (recent |> List.filter _.Strike.IsSome |> List.length)

for part in [ "253-dev-head-a"; "253-dev-head-b"; "288-head1"; "288-head2"; "arc-soak-head"; "arc-soak-new" ] do
    let mine = offs |> List.filter (fun o -> o.Story.Contains(part + "/"))
    printfn "  %s: %d stand-offs, %d would strike" part mine.Length (mine |> List.filter (fun o -> o.Strike.IsSome && not o.Safe && not o.Arc && o.Xp <= o.Low / 2) |> List.length)

if fsi.CommandLineArgs.Length > 2 then
    File.WriteAllLines(
        fsi.CommandLineArgs[2],
        [ for o in offs |> List.filter (fun o -> o.Length >= 3) do
              let foes = o.Foes |> List.map (fun f -> f.Name + " [" + (f.StatBlock |> Option.defaultValue "-") + "]") |> String.concat ", "
              let strike = o.Strike |> Option.map string |> Option.defaultValue "-"
              $"{o.Story}\t{o.First}\t{o.Length}\t{o.Named}\t{o.Xp}\t{o.Arc}\t{o.Safe}\t{strike}\t{foes}\t{o.Told}" ]
    )
