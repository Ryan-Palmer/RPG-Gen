// Offline, no model: with which stat block is each planned danger, foe and gang made, how often does a Hostile reach the
// party, and where does experience come from? Reads saved runs and stories by hand of 20 pages or more. The names of a
// story's people go to the rows file only, which is not committed.
// Usage: dotnet fsi spikes/foes-582/count.fsx <rows file> <folder of a run or of stories> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let rows, roots = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2..] |> List.ofArray

let ofRun (run: string) =
    [ for text in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
          match Json.deserialize<Scorecard.SavedPage> text with
          | Ok saved -> $"{saved.Scenario}-s{saved.Seed}", saved.Page
          | Error _ -> () ]
    |> List.groupBy fst
    |> List.map (fun (story, pages) -> $"{Path.GetFileName run}/{story}", pages |> List.map snd |> List.sortBy _.Number)

let ofFolder (root: string) =
    [ for folder in Directory.GetDirectories root do
          match
              (try
                  Store.loadWith ignore (Store.StoriesRoot root) (Path.GetFileName folder)
               with error ->
                   Error error.Message)
          with
          | Ok story when not story.Pages.IsEmpty -> $"by hand/{Path.GetFileName folder}", story.Pages
          | _ -> () ]

/// Pages the story plays, not those that it was started from.
let stories =
    roots
    |> List.collect (fun root ->
        try
            (if File.Exists(Path.Combine(root, "pages.jsonl")) then ofRun root else ofFolder root)
        with _ ->
            [])
    |> List.filter (fun (_, pages) -> pages.Length >= 20 && pages.Head.Number = 0)
    // One story played in two runs counts once.
    |> List.distinctBy (fun (_, pages) -> pages |> List.map _.Narration)

type Cast =
    { Story: string
      Pages: int
      Entry: CastEntry
      OwnsFront: bool
      Group: bool
      Made: Character option
      EverHostile: bool
      Fought: bool
      Met: int
      Dead: bool
      Act: int
      ByPlan: bool
      InEvent: bool
      InTurn: bool }

type Told =
    { Name: string
      Pages: int
      Fights: int
      HostileHere: int
      Xp: (string * int) list
      Level: int
      Heroes: int
      Threats: int
      Nights: int
      QuestsDone: int
      QuestsOpen: int
      ActsEnded: int
      Marches: int
      Closed: bool
      Asked: int
      AskedRefused: int
      AskedPaidByCode: int
      Beats: int
      EndedActs: (bool * bool * bool * bool) list
      FightsBy: string list
      SidesDone: int
      Sides: int }

let read (name: string, pages: Page list) =
    let folded =
        pages
        |> List.scan (fun (world, _) page -> Evolve.fold world (Evolve.pageEvents page), Some page) (Evolve.empty, None)
        |> List.tail
        |> List.map fst

    let last = List.last folded
    let events = pages |> List.collect Evolve.pageEvents

    let hostileEver =
        folded
        |> List.collect (fun world ->
            world.Characters.Values
            |> Seq.filter (fun one -> one.Attitude = Hostile)
            |> Seq.map _.Id
            |> List.ofSeq)
        |> Set.ofList

    let foughtEver =
        events
        |> List.collect (function
            | FightBegan fight -> fight.Order |> List.map _.Id
            | CombatantJoined joined -> [ joined.Id ]
            | _ -> [])
        |> Set.ofList

    let xp =
        [ for page in pages do
              let events = Evolve.pageEvents page
              let first = World.heroes last |> List.tryHead |> Option.map _.Id

              let amount =
                  events
                  |> List.sumBy (function
                      | XpGained(who, amount) when Some who = first -> amount
                      | _ -> 0)

              if amount > 0 then
                  let source =
                      if page.Number = 0 then
                          "the opening, for heroes who begin above level 1"
                      elif
                          events
                          |> List.exists (function
                              | QuestEnded(_, Completed _) -> true
                              | _ -> false)
                      then
                          "a job done"
                      elif events |> List.exists (fun event -> event.IsFoesPaid || event.IsFightEnded) then
                          "foes"
                      elif not (page.Requested |> List.exists _.IsAwardXp) then
                          "nothing we know"
                      else
                          "the storyteller's own"

                  source, amount ]

    let cast =
        match last.Arc with
        | None -> []
        | Some arc ->
            let owners = arc.Acts |> List.choose _.Front.Owner |> Set.ofList

            [ for entry in arc.Cast do
                  if entry.Kind = CastPerson || entry.Kind = CastCreature then
                      let id =
                          match entry.Bound with
                          | Some(EntityRef.Character id, _) -> Some id
                          | _ -> None

                      let made =
                          id
                          |> Option.bind last.Characters.TryFind
                          |> Option.filter (fun one -> one.Kind = NonPlayer && one.Joined.IsNone)
                      // Made by code from the plan: its part in the story is the plan's own.
                      { Story = name
                        Pages = pages.Length
                        Entry = entry
                        OwnsFront = owners.Contains entry.Key
                        Group = BandWords.isPlanned entry.Name entry.Role
                        Made = made
                        EverHostile = id |> Option.exists hostileEver.Contains
                        Fought = id |> Option.exists foughtEver.Contains
                        Met =
                          (match made with
                           | Some one ->
                               folded
                               |> List.tail
                               |> List.filter (fun world ->
                                   world.Characters.TryFind one.Id
                                   |> Option.exists (fun now ->
                                       now.Location = world.PartyLocation && not (now.Tags.Contains "hidden")))
                               |> List.length
                           | None -> 0)
                        Dead = made |> Option.exists (fun one -> one.Life = Dead)
                        Act =
                          arc.Acts
                          |> List.tryFind (fun act -> act.Front.Owner = Some entry.Key)
                          |> Option.map _.Number
                          |> Option.defaultValue 0
                        InEvent = arc.Beats |> List.exists (fun beat -> List.contains entry.Key beat.Needs)
                        InTurn = arc.Beats |> List.exists (fun beat -> beat.Turn && List.contains entry.Key beat.Needs)
                        ByPlan = made |> Option.exists (fun one -> one.Concept = entry.Role) } ]

    cast,
    { Name = name
      Pages = pages.Length - 1
      Fights = events |> List.filter _.IsFightBegan |> List.length
      HostileHere =
        folded
        |> List.tail
        |> List.filter (fun world -> not (Encounter.foesAt world world.PartyLocation).IsEmpty)
        |> List.length
      Xp = xp
      Level = (World.heroes last |> List.map _.Level |> List.fold max 1)
      Heroes = (World.heroes last).Length
      Threats =
        events
        |> List.filter (function
            | RoadStopped stop -> stop.Kind = RoadKind.Threat
            | _ -> false)
        |> List.length
      Nights = events |> List.filter _.IsLongRestEnded |> List.length
      QuestsDone =
        events
        |> List.filter (function
            | QuestEnded(_, Completed _) -> true
            | _ -> false)
        |> List.length
      QuestsOpen = last.Quests.Values |> Seq.length
      ActsEnded =
        last.Arc
        |> Option.map (fun arc -> arc.Acts |> List.filter _.Ended.IsSome |> List.length)
        |> Option.defaultValue 0
      Marches = events |> List.filter _.IsRoadStopped |> List.length
      Closed = last.Arc |> Option.exists _.Closed.IsSome
      Asked = pages |> List.filter (fun page -> page.Requested |> List.exists _.IsAwardXp) |> List.length
      AskedRefused = pages |> List.filter (fun page -> page.Rejected |> List.exists _.Op.IsAwardXp) |> List.length
      AskedPaidByCode =
        pages
        |> List.filter (fun page ->
            page.Requested |> List.exists _.IsAwardXp && Evolve.pageEvents page |> List.exists _.IsFoesPaid)
        |> List.length
      // Whose fight each was: who stood on the other side, by where they came from.
      FightsBy =
        [ for page, before in List.zip pages (Evolve.empty :: (folded |> List.truncate (folded.Length - 1))) do
              for event in Evolve.pageEvents page do
                  match event with
                  | FightBegan fight ->
                      let foes = fight.Order |> List.filter (fun one -> one.Side = FoeSide) |> List.map _.Id

                      let owners =
                          last.Arc
                          |> Option.map (fun arc -> arc.Acts |> List.choose _.Front.Owner)
                          |> Option.defaultValue []

                      let bound =
                          last.Arc
                          |> Option.map (fun arc ->
                              arc.Cast
                              |> List.choose (fun entry ->
                                  match entry.Bound with
                                  | Some(EntityRef.Character id, _) -> Some(id, List.contains entry.Key owners)
                                  | _ -> None))
                          |> Option.defaultValue []

                      let roadside =
                          before.Stops
                          |> List.exists (fun stop -> stop.Kind = RoadKind.Threat && stop.Place = before.PartyLocation)

                      if foes |> List.exists (fun foe -> List.contains (foe, true) bound) then "an act's danger"
                      elif foes |> List.exists (fun foe -> List.contains (foe, false) bound) then "others of the plan"
                      elif roadside then "a threat on the road"
                      else "somebody a page or the opening made"
                  | _ -> () ]
      Sides = last.Sides.Length
      SidesDone =
        last.Sides
        |> List.filter (fun side -> side.Beats |> List.exists (fun beat -> beat.Turn && beat.Reached.IsSome))
        |> List.length
      Beats =
        last.Arc
        |> Option.map (fun arc -> arc.Beats |> List.filter _.Reached.IsSome |> List.length)
        |> Option.defaultValue 0
      // Of the acts that ended, their danger: made, met by the party, ever hostile, ever in a fight.
      EndedActs =
        [ match last.Arc with
          | None -> ()
          | Some arc ->
              for act in arc.Acts do
                  if act.Ended.IsSome then
                      match cast |> List.tryFind (fun one -> Some one.Entry.Key = act.Front.Owner) with
                      | Some owner -> owner.Made.IsSome, owner.Met > 0, owner.EverHostile, owner.Fought
                      | None -> false, false, false, false ] }

let all = stories |> List.map read
let cast, told = all |> List.collect fst, all |> List.map snd

let blockOf one =
    one.Made
    |> Option.map (fun made -> made.StatBlock |> Option.defaultValue "none")
    |> Option.defaultValue "never made"

let share part whole = if whole = 0 then 0 else 100 * part / whole

let table title (some: Cast list) =
    let made = some |> List.filter _.Made.IsSome

    printfn
        $"\n{title}: {some.Length} planned, {made.Length} made; ever hostile {made |> List.filter _.EverHostile |> List.length}, ever in a fight {made |> List.filter _.Fought |> List.length}, dead {made |> List.filter _.Dead |> List.length}; with the party on a page {made |> List.filter (fun one -> one.Met > 0) |> List.length}"

    for byPlan, those in made |> List.groupBy _.ByPlan do
        let blocks =
            those
            |> List.countBy blockOf
            |> List.sortByDescending snd
            |> List.map (fun (block, count) -> $"{block} {count}")
            |> String.concat ", "

        printfn $"""  {if byPlan then "made by code" else "made by a page"}: {blocks}"""

printfn $"{stories.Length} stories, {told |> List.sumBy _.Pages} pages after the opening"
table "Who owns an act's danger" (cast |> List.filter _.OwnsFront)
table "  of these, creatures" (cast |> List.filter (fun one -> one.OwnsFront && one.Entry.Kind = CastCreature))
table "  of these, groups" (cast |> List.filter (fun one -> one.OwnsFront && one.Group))

table
    "  of these, one person"
    (cast |> List.filter (fun one -> one.OwnsFront && not one.Group && one.Entry.Kind = CastPerson))

table "Other creatures" (cast |> List.filter (fun one -> not one.OwnsFront && one.Entry.Kind = CastCreature))
table "Other groups" (cast |> List.filter (fun one -> not one.OwnsFront && one.Group && one.Entry.Kind = CastPerson))

table
    "Other people"
    (cast |> List.filter (fun one -> not one.OwnsFront && not one.Group && one.Entry.Kind = CastPerson))

for act in 1..3 do
    table $"The danger of act {act}" (cast |> List.filter (fun one -> one.Act = act))

let part title (some: Told list) =
    let pages = some |> List.sumBy _.Pages
    let sum of' = some |> List.sumBy of'
    let none = some |> List.filter _.Xp.IsEmpty |> List.length
    printfn $"\n{title}: {some.Length} stories, {pages} pages"

    printfn
        $"  fights {sum _.Fights}, one in {pages / max 1 (sum _.Fights)} pages; stories with none {some |> List.filter (fun one -> one.Fights = 0) |> List.length}"

    printfn
        $"  pages with a hostile at the party's place {sum _.HostileHere} ({share (sum _.HostileHere) pages}%%); stories with none {some |> List.filter (fun one -> one.HostileHere = 0) |> List.length}"

    printfn
        $"  quests {sum _.QuestsOpen}, done {sum _.QuestsDone}; acts ended {sum _.ActsEnded}; books closed {some |> List.filter _.Closed |> List.length}; long rests {sum _.Nights}; stops on the road {sum _.Marches}, a threat {sum _.Threats}"

    printfn
        $"  stories with no experience {none}; reached level 2 or more {some |> List.filter (fun one -> one.Level > 1) |> List.length}"

    printfn
        $"  AwardXp asked for on {sum _.Asked} pages: refused {sum _.AskedRefused}, code paid for foes there {sum _.AskedPaidByCode}; the plan's events that happened {sum _.Beats}"

    printfn $"  side jobs taken {sum _.Sides}, past their climax {sum _.SidesDone}"

    for who, fights in some |> List.collect _.FightsBy |> List.countBy id |> List.sortByDescending snd do
        printfn $"  fights with {who}: {fights}"

    let ended = some |> List.collect _.EndedActs
    let count test = ended |> List.filter test |> List.length

    printfn
        $"  the danger of the {ended.Length} acts that ended: made {count (fun (made, _, _, _) -> made)}, met {count (fun (_, met, _, _) -> met)}, ever hostile {count (fun (_, _, hostile, _) -> hostile)}, ever in a fight {count (fun (_, _, _, fought) -> fought)}"

    for source, amounts in some |> List.collect _.Xp |> List.groupBy fst do
        printfn $"  XP from {source}: {amounts.Length} times, {amounts |> List.sumBy snd} for a hero in all"

printfn
    $"\nOf the owners an event needs {cast |> List.filter (fun one -> one.OwnsFront && one.InEvent) |> List.length}, a turning point {cast |> List.filter (fun one -> one.OwnsFront && one.InTurn) |> List.length}"

part "All" told
part "By hand" (told |> List.filter _.Name.StartsWith("by hand"))

part
    "The player-bot (long, answers, roads, endurance)"
    (told
     |> List.filter (fun one -> System.Text.RegularExpressions.Regex.IsMatch(one.Name, "long|endur")))

part "20 to 39 pages" (told |> List.filter (fun one -> one.Pages < 40))
part "40 pages or more" (told |> List.filter (fun one -> one.Pages >= 40))

let line (one: Cast) =
    let mark flag word = if flag then word else "-"
    $"""{mark one.OwnsFront "danger"} | {one.Entry.Kind} | {mark one.Group "group"} | {blockOf one} | {mark one.ByPlan "code"} | {mark one.EverHostile "hostile"} | {mark one.Fought "fought"} | {one.Entry.Name} | {one.Entry.Role} | {one.Entry.Wants |> Option.defaultValue ""} | {one.Story}"""

File.WriteAllLines(
    rows,
    (cast |> List.map line) @ (told |> List.map (sprintf "%A" >> fun text -> text.Replace("\n", " ")))
)
