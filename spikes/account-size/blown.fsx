/// Saved stories grown to 300 pages, and a third book, without a model: does every request still fit (#594)? The growth is
/// the story's own: its later pages are told again and again, and each telling makes its people, places, things, facts, lore and
/// quests anew under other names. No chronicler's answer is ever kept, which is the worst case.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let read f = match StoryJudge.readStories (Path.Combine(@"I:\Repos\RPGGen\evals\runs", f)) with Ok s -> List.ofSeq (Seq.head s).Pages | Error e -> failwith e
let numbers = [| "Ash";"Birch";"Cedar";"Dun";"Elm";"Fen";"Gorse";"Heath";"Iron";"Jet";"Kelp";"Lime";"Moss";"Nettle";"Oak";"Pine" |]
let clone round (page: Page) : Event list =
    let mark = $"{numbers[round % numbers.Length]}{round}"
    let tag (s: string) = $"{s} {mark}"
    let place (LocationId id) = LocationId $"{id}-{round}"
    let made = page.Events |> List.tryPick (function LocationCreated p -> Some(place p.Id) | _ -> None)
    page.Events |> List.choose (function
        | LocationCreated p -> Some(LocationCreated { p with Id = place p.Id; Name = tag p.Name; Exits = [] })
        | CharacterCreated c when c.Kind = NonPlayer ->
            Some(CharacterCreated { c with Id = CharacterId $"{Id.character c.Id}-{round}"; Name = tag c.Name; Location = Option.defaultValue (LocationId "elsewhere") made; Equipped = Set.empty })
        | FactSet(k, v) -> Some(FactSet($"{k}-{round}", v))
        | LoreAdded t -> Some(LoreAdded $"{mark}: {t}")
        | QuestStarted q -> Some(QuestStarted { q with Id = QuestId $"{Id.quest q.Id}-{round}"; Title = tag q.Title })
        | QuestEnded(q, s) -> Some(QuestEnded(QuestId $"{Id.quest q}-{round}", s))
        | _ -> None)
let bare (page: Page) = { page with Events = []; Arced = None; Plotted = None; Counter = None; Asides = None; Chronicle = None; Actions = []; Rolls = []; Round = None }
let chronicled (pages: Page list) =
    if TablePrompts.chronicleDue pages then
        let last = List.last pages
        List.truncate (pages.Length - 1) pages @ [ { last with Chronicle = TablePrompts.foldedChronicle pages None } ]
    else pages
/// `source`'s turn pages again and again after `pages`, up to page `upTo`.
let grow (source: Page list) (upTo: int) (pages: Page list) =
    let turns = source |> List.filter (fun p -> p.Number > 0) |> Array.ofList
    [ pages.Length .. upTo ] |> List.fold (fun (pages: Page list) number ->
        let at = number - 1
        let round = 1 + at / turns.Length
        let like = turns[at % turns.Length]
        chronicled (pages @ [ { bare like with Number = number; Events = clone round like } ])) pages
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
let show label (pages: Page list) =
    let world = Evolve.ofPages pages
    let whole = (Slice.stateSlice world pages).Length
    let account = pages |> List.choose _.Chronicle |> List.tryLast |> Option.map _.WholeStory.Length |> Option.defaultValue 0
    let state = Slice.resolversState false world pages
    let told = (state.Split("THE STORY SO FAR") |> Array.last).Length
    printfn "%s: uncut %d letters (account %d, lore %d, people %d, places %d, quests %d); story kept %d" label whole account world.Lore.Length world.Characters.Count world.Locations.Count world.Quests.Count told
    printfn "    %s" (requests world pages |> List.map (fun (n, r) -> $"{n} {r.Length}") |> String.concat ", ")
let close (pages: Page list) arcs =
    let l = List.last pages
    List.truncate (pages.Length - 1) pages @ [ { l with Arced = Some((l.Arced |> Option.defaultValue []) @ arcs @ [ BookClosed l.Number ]) } ]
let first (s: Page list) (q: Sequel.Sequel) = [ { bare s.Head with Number = 0; Events = q.Setup @ (q.Tale |> List.map LoreAdded) } ]
for f in [ "20261229-235625-516-night-b-2"; "20261229-233814-516-night-a-5"; "20261229-183330-365-act-lands-on-1"; "20261229-201654-365-new-story" ] do
    let saved = read f
    printfn "== %s, %d pages" f saved.Length
    show "saved" saved
    let one = grow saved 300 saved
    show "page 300" one
    let arcs = saved |> List.collect (fun p -> (p.Arced |> Option.defaultValue []) @ p.Events) |> List.filter _.IsArcDrafted |> List.truncate 1
    match Sequel.ofBook "One" (close one []) with
    | Error e -> printfn "no second book: %s" e
    | Ok q ->
        let armed (pages: Page list) = match pages with p :: rest -> { p with Events = p.Events @ arcs } :: rest | [] -> []
        let two = armed (first saved q)
        show "book 2 opens" two
        let two = grow saved 100 two
        show "book 2 page 100" two
        match Sequel.ofBook "Two" (close two arcs) with
        | Error e -> printfn "no third book: %s" e
        | Ok r ->
            let armed (pages: Page list) = match pages with p :: rest -> { p with Events = p.Events @ arcs } :: rest | [] -> []
            let three = armed (first saved r)
            show "book 3 opens" three
            show "book 3 page 100" (grow saved 100 three)
