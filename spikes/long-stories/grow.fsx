/// The four stories of the endurance run grown to 800 pages, without a model: from which page is a request cut, and what falls out of it?
/// As `account-size/blown.fsx`, with things too. `dotnet fsi spikes/long-stories/grow.fsx <stories folder>`
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let numbers = [| "Ash";"Birch";"Cedar";"Dun";"Elm";"Fen";"Gorse";"Heath";"Iron";"Jet";"Kelp";"Lime";"Moss";"Nettle";"Oak";"Pine" |]
let clone (heroes: Set<string>) round (page: Page) : Event list =
    let mark = $"{numbers[round % numbers.Length]}{round}"
    let tag (s: string) = $"{s} {mark}"
    let place (LocationId id) = LocationId $"{id}-{round}"
    let made = page.Events |> List.tryPick (function LocationCreated p -> Some(place p.Id) | _ -> None)
    page.Events |> List.choose (function
        | LocationCreated p -> Some(LocationCreated { p with Id = place p.Id; Name = tag p.Name; Exits = [] })
        | CharacterCreated c when c.Kind = NonPlayer ->
            Some(CharacterCreated { c with Id = CharacterId $"{Id.character c.Id}-{round}"; Name = tag c.Name; Location = Option.defaultValue (LocationId "elsewhere") made; Equipped = Set.empty })
        | ItemCreated item ->
            let holder =
                match item.Holder with
                | InLocation l -> InLocation(match made with Some m -> m | None -> l)
                | HeldBy(CharacterId who) when heroes.Contains who -> item.Holder
                | HeldBy(CharacterId who) -> HeldBy(CharacterId $"{who}-{round}")
                | InContainer(ItemId box) -> InContainer(ItemId $"{box}-{round}")
            Some(ItemCreated { item with Id = ItemId $"{Id.item item.Id}-{round}"; Name = tag item.Name; Holder = holder })
        | FactSet(k, v) -> Some(FactSet($"{k}-{round}", v))
        | LoreAdded t -> Some(LoreAdded $"{mark}: {t}")
        | QuestStarted q -> Some(QuestStarted { q with Id = QuestId $"{Id.quest q.Id}-{round}"; Title = tag q.Title })
        | QuestEnded(q, s) -> Some(QuestEnded(QuestId $"{Id.quest q}-{round}", s))
        | _ -> None)
let bare (page: Page) = { page with Events = []; Arced = None; Plotted = None; Counter = None; Asides = None; Chronicle = None; Actions = []; Rolls = []; Round = None }
/// `keep`: is this entry (the nth) the chronicler's own, of 1,300 letters? Else code writes it.
let chronicled (keep: int -> bool) (pages: Page list) =
    if TablePrompts.chronicleDue pages then
        let last = List.last pages
        let count = pages |> List.filter _.Chronicle.IsSome |> List.length
        let entry =
            TablePrompts.foldedChronicle pages None
            |> Option.map (fun entry -> if keep count then { entry with WholeStory = entry.WholeStory.Substring(max 0 (entry.WholeStory.Length - 1300)) } else entry)
        List.truncate (pages.Length - 1) pages @ [ { last with Chronicle = entry } ]
    else pages
/// `source`'s turn pages again and again after `pages`, up to page `upTo`.
let grow keep (source: Page list) (upTo: int) (pages: Page list) =
    let heroes = (Evolve.ofPages pages).Party |> List.map Id.character |> set
    let turns = source |> List.filter (fun p -> p.Number > 0) |> Array.ofList
    [ pages.Length .. upTo ] |> List.fold (fun (pages: Page list) number ->
        let at = number - 1
        let round = 1 + at / turns.Length
        let like = turns[at % turns.Length]
        chronicled keep (pages @ [ { bare like with Number = number; Summary = $"P{number}, {like.Summary}"; Events = clone heroes round like } ])) pages
let requests (world: World) (pages: Page list) =
    let seen = PlayersView.seen pages "" world
    [ "resolver", Slice.resolversState false world pages
      "narrator", Slice.narratorsState false seen pages
      "interpreter", (Interpret.view world pages).Slice
      "chronicler", TablePrompts.chronicleUser "One" [ "a"; "b" ] pages
      "plot step", NotebookPrompts.plotUser world pages { Secret = true; Clock = true; Scene = true } None
      match world.Arc with
      | None -> ()
      | Some arc ->
          "reviser", ArcPrompts.reviseUser world pages arc (ActBreak 1)
          "routes", ArcPrompts.routesUser None world pages arc arc.Beats
          for act in List.tryLast arc.Acts |> Option.toList do
              "act writer", ArcPrompts.detailUser None world pages arc act
              "nights", NightPrompts.nightsUser world pages arc act [] arc.Cast ]

let root = Store.StoriesRoot(fsi.CommandLineArgs |> Array.last)
let letters label (pages: Page list) =
    let world = Evolve.ofPages pages
    let whole = Slice.stateSlice world pages
    let cut = Slice.resolversState false world pages
    let has (text: string) = text <> "" && cut.Contains text
    // The grown pages only: each names its own number.
    let grown = [ for page in pages do if page.Summary.StartsWith $"P{page.Number}, " then page.Number ]
    let told = grown |> List.filter (fun number -> has $"P{number}, ")
    let gap = List.pairwise (61 :: told @ [ pages.Length ]) |> List.map (fun (one, next) -> next - one - 1) |> List.max
    let account = pages |> List.choose _.Chronicle |> List.tryLast |> Option.map _.WholeStory.Length |> Option.defaultValue 0
    let described = world.Locations.Values |> Seq.filter (fun place -> place.Description <> "") |> Seq.toList
    let largest, size = requests world pages |> List.map (fun (name, text) -> name, text.Length) |> List.maxBy snd
    printfn "%s: uncut %d, sent %d, largest %s %d; account %d; in the state: lore %d of %d, facts %d of %d, looks %d of %d, quests %d (active %d), people %d; grown pages told %d of %d, the oldest %s, the longest stretch untold %d"
        label whole.Length cut.Length largest size account
        (world.Lore |> List.filter has |> List.length) world.Lore.Length
        (world.Facts |> Seq.filter (fun pair -> has $"{pair.Key} = {pair.Value}") |> Seq.length) world.Facts.Count
        (described |> List.filter (fun place -> has place.Description) |> List.length) described.Length
        world.Quests.Count (world.Quests.Values |> Seq.filter _.Status.IsActive |> Seq.length) world.Characters.Count told.Length grown.Length
        (told |> List.tryHead |> Option.map string |> Option.defaultValue "none") gap
for folder in Directory.GetDirectories(fsi.CommandLineArgs |> Array.last) do
    match Store.load root (Path.GetFileName folder) with
    | Error why -> printfn "%s: %A" folder why
    | Ok story ->
        printfn "== %s" (Path.GetFileName folder)
        for name, keep in [ "code writes every entry", (fun _ -> false); "the chronicler keeps every second one", (fun count -> count % 2 = 0) ] do
            printfn "  %s" name
            let long = grow keep story.Pages 800 story.Pages
            let at number = List.truncate (number + 1) long
            let sections = (Slice.stateSlice (Evolve.ofPages (at 400)) (at 400)).Replace("\r", "").Split "\n\n" |> Array.map (fun part -> part.Trim().Split('\n')[0], part.Length)
            printfn "    longest parts at 400: %A" (sections |> Array.sortByDescending snd |> Array.truncate 6)
            for number in [ 60; 100; 200; 400; 800 ] do letters $"    {number}" (at number)
            let isOver number = let pages = at number in (Slice.stateSlice (Evolve.ofPages pages) pages).Length > Slice.longestState
            printfn "    first cut at page %s" ([ 60 .. 5 .. 800 ] |> List.tryFind isOver |> Option.map string |> Option.defaultValue "none")
