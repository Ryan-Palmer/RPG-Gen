// #572: the party is at the place of an act 1 event that waits, and a person the event needs is alive elsewhere. How did that come about, did the event
// come, did the act end? Saved runs, no model.
//   dotnet fsi spikes/away-572/away.fsx <first run stamp> [cases]
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let since = fsi.CommandLineArgs[1]
let long = fsi.CommandLineArgs.Length > 2
type Case =
    { Run: string; Story: string; Pages: Page list; Worlds: World list; Arc: Arc; Beat: Beat; Entry: CastEntry; Id: CharacterId; Place: LocationId; At: int }
let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let run = string (Path.GetFileName folder)
          if run >= since && run < "20261228-0515" then   // frozen: sessions go on saving runs
              match (try StoryJudge.readStories folder with _ -> Error "") with
              | Ok found -> for one in found do if one.Pages.Length > 10 then run, one
              | Error _ -> () ]
    |> List.distinctBy (fun (_, one) -> one.Pages |> List.tryItem 8 |> Option.map _.Narration)
let ended (arc: Arc) = arc.Acts |> List.tryFind (fun act -> act.Number = 1) |> Option.bind _.Ended
let cases, others =
    [ for run, one in stories do
          let worlds = one.Pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
          match (List.last worlds).Arc with
          | None -> ()
          | Some arc ->
              for beat in arc.Beats do
                  if beat.Act = 1 then
                      match StoryArc.placeNeed arc.Cast beat |> Option.bind StoryArc.entityOf with
                      | Some(EntityRef.Location place) ->
                          for entry in arc.Cast do
                              match StoryArc.entityOf entry with
                              | Some(EntityRef.Character id) when entry.Kind = CastPerson && List.contains entry.Key beat.Needs ->
                                  let missed =
                                      List.zip one.Pages worlds
                                      |> List.tryFind (fun (page, world) ->
                                          world.PartyLocation = place && page.Number > 0
                                          && beat.Reached |> Option.forall (fun reached -> page.Number < reached)
                                          && beat.Lost |> Option.forall (fun lost -> page.Number < lost)
                                          && world.Characters.TryFind id |> Option.exists (fun who -> who.Location <> place && who.Life <> Dead && not (List.contains id world.Party)))
                                  { Run = run; Story = $"{one.Scenario}/{one.Seed}"; Pages = one.Pages; Worlds = worlds; Arc = arc; Beat = beat; Entry = entry; Id = id; Place = place
                                    At = missed |> Option.map (fst >> _.Number) |> Option.defaultValue -1 }
                              | _ -> ()
                      | _ -> () ]
    |> List.partition (fun case -> case.At >= 0)
let withParty = others |> List.filter (fun case -> List.zip case.Pages case.Worlds |> List.exists (fun (page, world) -> page.Number > 0 && world.PartyLocation = case.Place && List.contains case.Id world.Party && case.Beat.Reached |> Option.forall (fun reached -> page.Number < reached)))
printfn $"the person travels with the party when it stands there: {withParty.Length}"
let name (case: Case) (place: LocationId) = World.placeName (List.last case.Worlds) place
let who (case: Case) = (List.last case.Worlds).Characters[case.Id]
/// How they came to be elsewhere when the party first stood there: the last thing that put them where they were.
let how (case: Case) =
    let until = case.Pages |> List.filter (fun page -> page.Number <= case.At)
    let made = until |> List.tryPick (fun page -> Evolve.pageEvents page |> List.tryPick (function CharacterCreated one when one.Id = case.Id -> Some(page.Number, one.Location) | _ -> None))
    let moves = [ for page in until do for event in Evolve.pageEvents page do match event with CharacterMoved(id, toward) when id = case.Id -> page.Number, toward | _ -> () ]
    let told = [ for page in until do if page.Number > 0 && page.Narration.Contains((who case).Name, StringComparison.OrdinalIgnoreCase) then page.Number ]
    let opening = case.Pages.Head.Narration.Contains((who case).Name, StringComparison.OrdinalIgnoreCase)
    let start = case.Worlds.Head.PartyLocation
    let kind =
        match moves, made with
        | _ :: _, _ -> "moved by a page"
        | [], Some(0, place) when place = start -> "made at the start place with the opening"
        | [], Some(0, _) -> "made with the opening, elsewhere"
        | [], Some _ -> "made by a later page"
        | [], None -> "not made by an event"
    kind, made, moves, told, opening
let away (case: Case) =
    // On how many pages the party ended there while the event waited and the person was elsewhere.
    List.zip case.Pages case.Worlds
    |> List.filter (fun (page, world) ->
        world.PartyLocation = case.Place && page.Number > 0
        && case.Beat.Reached |> Option.forall (fun reached -> page.Number < reached)
        && (world.Characters.TryFind case.Id |> Option.exists (fun one -> one.Location <> case.Place)))
    |> List.length
let atEvent (case: Case) =
    case.Beat.Reached |> Option.map (fun page ->
        let world = case.Worlds[page]
        let one = world.Characters[case.Id]
        let given = Evolve.pageEvents case.Pages[page] |> List.exists _.IsBeatGiven
        let where = if one.Life = Dead then "dead" elif List.contains case.Id world.Party then "with the party" elif one.Location = world.PartyLocation then "here" else "ELSEWHERE"
        let named = case.Pages[page].Narration.Contains(one.Name, StringComparison.OrdinalIgnoreCase)
        page, given, where, named)
printfn $"stories {stories.Length}; events {cases.Length + others.Length}; the person elsewhere {cases.Length}, in {cases |> List.distinctBy (fun case -> case.Run, case.Story) |> List.length} stories"
let table (title: string) (key: Case -> string) =
    printfn $"\n{title}"
    for one, some in cases |> List.groupBy key |> List.sortByDescending (snd >> List.length) do
        let came = some |> List.filter _.Beat.Reached.IsSome |> List.length
        printfn $"  {some.Length}\tcame {came}\t{one}"
table "HOW" (fun case -> let kind, _, _, _, _ = how case in kind)
table "HOW and whether a page has named them" (fun case ->
    let kind, _, _, told, opening = how case
    let words = if not told.IsEmpty then "named on a later page" elif opening then "named only in the opening" else "never named"
    $"{kind} | {words}")
table "WHEN IT CAME" (fun case -> match atEvent case with None -> "never" | Some(_, given, where, named) -> $"given {given}, person {where}, named on the page {named}")
table "PAGES STOOD THERE" (fun case -> string (min 4 (away case)))
let story (case: Case) = case.Run, case.Story
let acts some = some |> List.distinctBy story |> List.filter (fun case -> (ended case.Arc).IsSome) |> List.length, some |> List.distinctBy story |> List.length
let hit = cases |> List.map story |> set
printfn $"\nact 1 ended: stories with such an event %A{acts cases}, the others %A{acts (others |> List.filter (fun case -> not (hit.Contains(story case))))}"
let turns = cases |> List.filter _.Beat.Turn
printfn $"turning points among them {turns.Length}, came {turns |> List.filter _.Beat.Reached.IsSome |> List.length}"

// ---------- finer: who put them there, were they seen or only spoken of, and a fair comparison ----------
let present (case: Case) = List.contains case.Entry.Key case.Arc.Opening.Present
let says (name: string) (page: Page) = page.Narration.Contains(name, StringComparison.OrdinalIgnoreCase)
/// Named on a page that began or ended where the log has them: the players may have seen them there.
let seenOn (case: Case) =
    [ for number in 0 .. case.At do
          let after = case.Worlds[number]
          let before = if number = 0 then after else case.Worlds[number - 1]
          let near (world: World) = world.Characters.TryFind case.Id |> Option.exists (fun one -> one.Location = world.PartyLocation || one.Location = after.PartyLocation)
          if says (who case).Name case.Pages[number] && (near before || near after) then number ]
let source (case: Case) =
    let kind, made, _, _, _ = how case
    if kind.StartsWith "moved" then "moved by a page"
    elif present case then "the opening's own people"
    elif made |> Option.exists (fst >> (=) 0) then "a clue's holder, made by code where the party was (page 0)"
    else
        let page, _ = made.Value
        let byAnswer = case.Pages[page].Events |> List.exists (function CharacterCreated one when one.Id = case.Id -> true | _ -> false)
        let byArc = case.Pages[page].Arced.IsSome
        $"made later (in the page's own events {byAnswer}, plot step {byArc})"
table "WHO PUT THEM THERE" source
table "WHO, and seen" (fun case ->
    let _, _, _, told, _ = how case
    let seen = seenOn case
    let words = if not seen.IsEmpty then "SEEN where they are" elif not told.IsEmpty then "only spoken of" else "never named"
    $"{words} | {source case}")
table "SEEN, any source" (fun case ->
    let _, _, _, told, _ = how case
    if not (seenOn case).IsEmpty then "seen" elif not told.IsEmpty then "only spoken of" else "never named")
/// Held by `awaited` on how many pages that ended there.
let held (case: Case) =
    [ for number in 1 .. case.Pages.Length - 1 do
          let world = case.Worlds[number]
          if world.PartyLocation = case.Place && case.Beat.Reached |> Option.forall (fun reached -> number < reached)
             && StoryArc.awaited world (List.truncate (number + 1) case.Pages) case.Beat <> [] then number ]
let heldPages = cases |> List.collect (fun case -> held case |> List.map (fun number -> story case, case.Beat.Key, number)) |> List.distinct
printfn $"\npages on which `awaited` holds one of these events: {heldPages.Length}, in {heldPages |> List.distinctBy (fun (one, _, _) -> one) |> List.length} stories; events held at least once {heldPages |> List.distinctBy (fun (one, key, _) -> one, key) |> List.length}"
let stood (case: Case) =
    List.zip case.Pages case.Worlds
    |> List.filter (fun (page, world) -> page.Number > 0 && world.PartyLocation = case.Place && case.Beat.Reached |> Option.forall (fun reached -> page.Number <= reached))
let control = others |> List.filter (fun case -> not (stood case).IsEmpty)
let rate (some: Case list) = $"{some |> List.filter _.Beat.Reached.IsSome |> List.length} of {some.Length}"
for turn in [ false; true ] do
    let pick (some: Case list) = some |> List.filter (fun case -> case.Beat.Turn = turn)
    printfn $"turning points {turn}: came, the person elsewhere {rate (pick cases)}; the person there {rate (pick control)}"
let smaller = cases |> List.filter (fun case -> not case.Beat.Turn && (stood case).Length >= 3)
printfn $"smaller events, party there on 3 pages or more: elsewhere {rate smaller}; there {rate (control |> List.filter (fun case -> not case.Beat.Turn && (stood case).Length >= 3))}"
// Would the act end turn on them? The turning point waits for them itself, or for smaller events that do.
let blocked = cases |> List.filter (fun case -> (ended case.Arc).IsNone)
printfn $"in stories whose act 1 did not end: {blocked.Length} events, {blocked |> List.filter _.Beat.Turn |> List.length} of them the turning point"
// How the page's log had the person when the event was told.
for case in cases do
    match atEvent case with
    | Some(page, given, "ELSEWHERE", named) ->
        let words = case.Pages[page].Narration.Replace("\n", " ")
        printfn $"\nTOLD {case.Run} {case.Story} p{page} given {given} named {named} {(who case).Name} ({source case}) needs of: {case.Beat.What}\n   PAGE {words}"
    | _ -> ()

// ---------- those seen elsewhere: do the event's words need them, and could they have walked? ----------
printfn "\nSEEN ELSEWHERE"
let needsWords (case: Case) =
    let words (text: string) = StoryArc.nameWords text |> set
    let own = words (who case).Name - set [ "the"; "a"; "an"; "of" ] + (words case.Entry.Name - set [ "the"; "a"; "an"; "of" ])
    not (Set.intersect own (words case.Beat.What)).IsEmpty
let seenCases = cases |> List.filter (seenOn >> List.isEmpty >> not)
let placeInWords (case: Case) = case.Beat.What.Contains(name case case.Place, StringComparison.OrdinalIgnoreCase)
let gapOf (case: Case) = case.At - List.max (seenOn case)
let able (case: Case) = Sheet.canAct case.Worlds[case.At].Characters[case.Id] && not ([ Grappled; Restrained ] |> List.exists case.Worlds[case.At].Characters[case.Id].Conditions.ContainsKey)
table "all: the event's words name the person" (fun case -> string (needsWords case))
printfn $"\nseen: {seenCases.Length}; words name them {seenCases |> List.filter needsWords |> List.length}; words name the place too {seenCases |> List.filter (fun case -> needsWords case && placeInWords case) |> List.length}; able to walk {seenCases |> List.filter able |> List.length}"
for named in [ true; false ] do
    printfn $"words name them {named}: pages since last seen, when the party first stood at the place"
    for gap, some in seenCases |> List.filter (needsWords >> (=) named) |> List.countBy gapOf |> List.sortBy fst do printfn $"   {gap}: {some}"
for named in [ true; false ] do
    let some = seenCases |> List.filter (needsWords >> (=) named)
    printfn $"held by awaited on {some |> List.sumBy (held >> List.length)} pages, {some |> List.filter _.Beat.Turn |> List.length} turning points, act not ended {some |> List.filter (fun case -> (ended case.Arc).IsNone) |> List.length} | words name them {named}"
// The person's attitude and what last was told of them, for the reader of this list.
for case in seenCases |> List.sortBy (fun case -> needsWords case, case.Run) do
    let one = case.Worlds[case.At].Characters[case.Id]
    let last = List.max (seenOn case)
    let text = case.Pages[last].Narration.Replace("\n", " ")
    let at = text.LastIndexOf(one.Name, StringComparison.OrdinalIgnoreCase)
    let cut = text.Substring(max 0 (at - 160), min 420 (text.Length - max 0 (at - 160)))
    let turn = if case.Beat.Turn then "TURN" else ""
    printfn $"\n[{needsWords case}] {case.Run.Substring 9} {case.Story} {turn} {one.Name} {one.Attitude} {one.Life} at {name case one.Location}, last seen p{last}; party at {name case case.Place} p{case.At}; held {held case |> List.length}; came {case.Beat.Reached}\n   EVENT {case.Beat.What}\n   LAST ..{cut}.."

// ---------- pages on which only the missing person holds an event, by today's own rule ----------
printfn "\nONLY THE PERSON HOLDS"
let soleHolds =
    [ for (run, name), some in cases |> List.groupBy story do
          let case = some.Head
          for number in 1 .. case.Pages.Length - 2 do
              let world = case.Worlds[number]
              let read = List.truncate (number + 1) case.Pages
              let beats = StoryArc.atParty world
              let page = case.Pages[number]
              let places = List.truncate (number + 1) case.Worlds |> List.map _.PartyLocation
              let stay = places |> List.rev |> List.takeWhile ((=) world.PartyLocation) |> List.length
              let returned = places |> List.truncate (places.Length - stay) |> List.contains world.PartyLocation
              if not beats.IsEmpty && beats |> List.forall (StoryArc.awaited world read >> List.isEmpty >> not)
                 && world.Combat.IsNone && not (Dangers.holds read world) && not (page.Events |> List.exists _.IsBeatGiven)
                 && not (Evolve.pageEvents page |> List.exists _.IsBeatGiven) && not returned then
                  yield (run, name), number, beats.Head ]
let heldStories = soleHolds |> List.distinctBy (fun (one, _, _) -> one)
let unended = cases |> List.filter (fun case -> (ended case.Arc).IsNone) |> List.map story |> set
printfn $"pages {soleHolds.Length}, stories {heldStories.Length}, in stories whose act 1 did not end {soleHolds |> List.filter (fun (one, _, _) -> unended.Contains one) |> List.length} pages; events {soleHolds |> List.distinctBy (fun (one, _, beat) -> one, beat.Key) |> List.length}, turning points {soleHolds |> List.filter (fun (_, _, beat) -> beat.Turn) |> List.distinctBy (fun (one, _, beat) -> one, beat.Key) |> List.length}"
let byWords = soleHolds |> List.choose (fun (one, number, beat) -> cases |> List.tryFind (fun case -> story case = one && case.Beat.Key = beat.Key) |> Option.map (fun case -> needsWords case, one, number, beat.Key))
for named, some in byWords |> List.groupBy (fun (named, _, _, _) -> named) do printfn $"  the words name the person {named}: pages {some.Length}, events {some |> List.distinctBy (fun (_, one, _, key) -> one, key) |> List.length}"

// ---------- packets for blind readers: every pair, only what the pages say ----------
if long then
    let folder = fsi.CommandLineArgs[3]
    Directory.CreateDirectory folder |> ignore
    let hashOf (case: Case) = Convert.ToHexString(Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes $"{case.Run}{case.Story}{case.Beat.Key}{case.Id}"))
    let ordered = cases |> List.sortBy hashOf |> List.indexed
    File.WriteAllLines(Path.Combine(folder, "key.tsv"), [ for index, case in ordered do $"w{index + 1}\t{case.Run}\t{case.Story}\t{StoryArc.beatKey case.Beat.Key}\t{(who case).Name}\tp{case.At}\t{needsWords case}\t{(seenOn case).IsEmpty |> not}\t{source case}\t{case.Beat.Turn}\t{case.Beat.Reached |> Option.defaultValue -1}" ])
    File.WriteAllText(Path.Combine(folder, "scenes.txt"), String.concat "\n\n" [
        for index, case in ordered do
            let shown = seenOn case
            let last = if shown.IsEmpty then 0 else List.max shown
            // The opening, the pages round the last sight of them, and the last three.
            let wanted = set ([ 0; 1 ] @ [ last - 1 .. last + 1 ] @ [ case.At - 2 .. case.At ]) |> Set.filter (fun number -> number >= 0 && number <= case.At)
            $"######## w{index + 1}\nPERSON: {(who case).Name}  ({case.Entry.Role})\nPLACE: {name case case.Place}\nSENTENCE: {case.Beat.What}\n"
            for number in wanted do
                let page = case.Pages[number]
                $"-- page {number}" + (if page.Input = "" then "" else $"\n[player] {page.Input}") + $"\n{page.Narration}"
            let left = [ 0 .. case.At ] |> List.filter (wanted.Contains >> not)
            if not left.IsEmpty then $"(pages left out: %A{left})" ])
    printfn $"packets {cases.Length} to {folder}"
if long then
    for case in cases do
        let kind, made, moves, told, opening = how case
        let madeAt = made |> Option.map (fun (page, place) -> $"p{page} {name case place}") |> Option.defaultValue "-"
        let moved = moves |> List.map (fun (page, place) -> $"p{page} {name case place}") |> String.concat "; "
        let turn = if case.Beat.Turn then "TURN" else ""
        printfn $"\n{case.Run} {case.Story} p{case.At} of {case.Pages.Length} {turn} | {(who case).Name} | {kind} | made {madeAt} | moves {moved} | told %A{told} opening {opening} | stood {away case} | came %A{atEvent case}\n   at {name case case.Place}: {case.Beat.What}"
