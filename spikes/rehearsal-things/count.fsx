// The rehearsal's faults with things and people, counted over the saved pages. No model.
//   dotnet fsi spikes/rehearsal-things/count.fsx <evals/runs> <first run> <report in .run>   (the report holds story text: never commit it)
// First: the rule before the mend, as a module of its own (4ae56e311 is the commit before it):
//   git show 4ae56e311:src/RPGGen.Core/Rules/OneThing.fs | sed 's/^module RPGGen.Core.OneThing/&Before/' > .run/OneThingBefore.fs
#load "../story-bugs/saved.fsx"
#load "../../.run/OneThingBefore.fs"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open Saved

let runs, first, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let pages =
    stories runs
    |> Seq.filter (fun (run, _) -> run >= first && not (run.Contains "sheet-2"))
    |> Seq.collect (fun story -> try turns story with _ -> [])
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq

let slug = Regex @"^[a-z0-9]+(?:-[a-z0-9]+)+$"
let isAway (turn: Turn) who =
    let at (world: World) = world.Characters.TryFind who |> Option.map _.Location
    let here = [ turn.Before.PartyLocation; turn.After.PartyLocation ]
    match at turn.Before, at turn.After with
    | Some was, Some is -> not (List.contains was here) && not (List.contains is here)
    | _ -> false

let faults (turn: Turn) =
    let page = turn.Page
    let refused = page.Rejected |> List.map _.Op
    let stood = page.Requested |> List.filter (fun op -> not (List.contains op refused))
    [ for op in stood do
          match op with
          | CreateCharacter spec -> for name in spec.Carrying do if slug.IsMatch name then "id-name carried", $"{spec.Name}: {name}"
          | CreateItem spec ->
              if slug.IsMatch spec.Name then "id-name made", spec.Name
              for item in turn.Before.Items.Values do
                  match item.Holder with
                  | HeldBy who when not (List.contains who turn.Before.Party) && turn.Before.Characters[who].Location = turn.Before.PartyLocation && Names.thingKey item.Name = Names.thingKey spec.Name ->
                      (if item.Kind.IsGear || item.Kind.IsTreasure then "made again, a person here has it" else "made again, a weapon or armour"), $"{Id.character who} {spec.Name} -> {spec.Destination}"
                  | _ -> ()
          | UpdateDescription(EntityRef.Character who, text) when isAway turn who -> "look of somebody away", $"{Id.character who}: {text}"
          | Damage(who, reason, _, _) when isAway turn who -> "hurt somebody away", $"{Id.character who}: {reason}"
          | AddCondition(who, condition, minutes) when isAway turn who -> "condition on somebody away", $"{Id.character who}: {condition} {minutes}"
          | MoveCharacter(who, Place "here") when turn.Before.Characters.TryFind who |> Option.exists (fun one -> one.Location = turn.Before.PartyLocation) && turn.Before.PartyLocation <> turn.After.PartyLocation ->
              "moved here and the party leaves", $"{Id.character who} is after at {turn.After.Characters[who].Location}, party {turn.After.PartyLocation}"
          | _ -> ()
      for no in page.Rejected do
          match no.Op with
          | TransferItem(id, Destination target) when no.Errors |> List.exists _.Contains("only within one place") ->
              let isPlace = turn.Before.Locations.ContainsKey(LocationId target)
              (if isPlace then "refused: thing to another place" else "refused: thing to somebody elsewhere"), $"{Id.item id} -> {target}"
          | _ -> ()
      if page.Beat.Contains "does not tend" then "care note", (Regex.Match(page.Beat, "But [^.]*does not tend[^.]*\.")).Value ]

let rows = pages |> List.collect (fun turn -> faults turn |> List.distinct |> List.map (fun (kind, what) -> kind, turn, what))
printfn "pages %d" pages.Length
for kind, some in rows |> List.groupBy (fun (kind, _, _) -> kind) do
    printfn "%s: %d on %d pages, %d stories" kind some.Length (some |> List.distinctBy (fun (_, turn, _) -> turn.Run, turn.Story, turn.Page.Number)).Length (some |> List.distinctBy (fun (_, turn, _) -> turn.Run, turn.Story)).Length

File.WriteAllLines(report, rows |> List.sortBy (fun (kind, _, _) -> kind) |> List.map (fun (kind, turn, what) -> $"{kind} | {turn.Run} {turn.Story} p{turn.Page.Number} | {what}\n   SAID {turn.Page.Input}\n   BEAT {turn.Page.Beat}"))

// What the log holds after the page under an id for a name, and what it may be.
let left =
    [ for turn in pages do
          let made = turn.Page.Requested |> List.choose (function CreateItem spec -> Some spec | _ -> None)
          for item in turn.After.Items.Values do
              if slug.IsMatch item.Name && not (turn.Before.Items.ContainsKey item.Id) then
                  let owner =
                      match item.Holder with
                      | HeldBy who -> turn.After.Characters[who].Name
                      | _ -> ""
                  let ownWords = Set.ofArray ((Slug.ofName owner).Split '-') + set [ "the"; "a"; "of"; "s" ]
                  let words = item.Name.Split '-' |> Array.filter (fun word -> not (ownWords.Contains word) && not (Regex.IsMatch(word, @"^\d+$")))
                  let bare = String.concat "-" words
                  let kind =
                      if turn.Before.Items.ContainsKey(ItemId item.Name) then "is an old thing's id"
                      elif turn.Before.Locations.ContainsKey(LocationId item.Name) || turn.Before.Characters.ContainsKey(CharacterId item.Name) then "is a place's or person's id"
                      elif bare = "" then "only the owner's name"
                      elif made |> List.exists (fun spec -> spec.Name <> item.Name && (Names.thingKey spec.Name = bare || spec.SrdKey = Some bare)) then "the answer makes it too, same name or key"
                      elif made |> List.exists (fun spec -> spec.Name <> item.Name && (Names.thingKey spec.Name).Split '-' |> Array.last = Array.last words) then "the answer makes one with the same last word"
                      else "alone"
                  kind, turn, $"{owner} | {item.Name} | {item.Kind} | made: " + (made |> List.map (fun spec -> $"{spec.Name}/{spec.SrdKey}") |> String.concat "; ") ]
printfn "id-names that stay: %d on %d pages" left.Length (left |> List.distinctBy (fun (_, turn, _) -> turn.Page.Input, turn.Page.Beat)).Length
for kind, some in left |> List.groupBy (fun (kind, _, _) -> kind) do printfn "   %s: %d" kind some.Length
File.WriteAllLines(report + ".left", left |> List.sortBy (fun (kind, _, _) -> kind) |> List.map (fun (kind, turn, what) -> $"{kind} | {turn.Run} {turn.Story} p{turn.Page.Number} | {what}"))
let looks =
    [ for turn in pages do
          let refused = turn.Page.Rejected |> List.map _.Op
          for op in turn.Page.Requested |> List.filter (fun op -> not (List.contains op refused)) do
              match op with
              | UpdateDescription(EntityRef.Character who, text) when List.contains who turn.Before.Party -> "hero", turn, text
              | UpdateDescription(EntityRef.Character who, text) when Regex.IsMatch(text, @"^(The|A|An) (\w+ )?(walls?|room|floor|water|tide|street|door|air|mist|house|sky|ground|building|boardwalk)", RegexOptions.IgnoreCase) -> "place's look on a person", turn, $"{Id.character who}: {text}"
              | _ -> () ]
for kind, some in looks |> List.groupBy (fun (kind, _, _) -> kind) do printfn "look: %s %d ops on %d pages" kind some.Length (some |> List.distinctBy (fun (_, turn, _) -> turn.Page.Input, turn.Page.Beat)).Length
File.WriteAllLines(report + ".looks", looks |> List.map (fun (kind, turn, what) -> $"{kind} | {turn.Run} {turn.Story} p{turn.Page.Number} | {what}"))


// What the mend does to the saved events of each page.
let itemsOf events = events |> List.choose (function ItemCreated item -> Some item | _ -> None)
let changed =
    [ for turn in pages do
          let page = turn.Page
          let refused = page.Rejected |> List.map _.Op
          let before = OneThingBefore.settle turn.Before page.Beat page.Requested refused page.Events
          let after = OneThing.settle turn.Before page.Beat page.Requested refused page.Events
          if after <> before then turn, before, after ]
let isIdName (item: Item) = slug.IsMatch item.Name
let gone = changed |> List.collect (fun (turn, before, after) -> itemsOf before |> List.filter (fun item -> itemsOf after |> List.exists (fun other -> other.Id = item.Id) |> not) |> List.map (fun item -> turn, item, after))
let idNames events = itemsOf events |> List.filter isIdName |> List.length
let goneOn = gone |> List.distinctBy (fun (turn, _, _) -> turn.Page.Input, turn.Page.Beat) |> List.length
let settled rule = pages |> List.sumBy (fun turn -> idNames (rule turn.Before turn.Page.Beat turn.Page.Requested (turn.Page.Rejected |> List.map _.Op) turn.Page.Events))
let was, now = settled OneThingBefore.settle, settled OneThing.settle
printfn "the mend: %d pages change; id-names %d -> %d; things that go: %d on %d pages" changed.Length was now gone.Length goneOn
let broken = changed |> List.filter (fun (turn, before, after) -> Invariants.check turn.Before (Evolve.fold turn.Before after) |> List.except (Invariants.check turn.Before (Evolve.fold turn.Before before)) <> [])
printfn "newly broken: %d" broken.Length
let hero (turn: Turn) events = itemsOf events |> List.filter (fun item -> match item.Holder with HeldBy who -> List.contains who turn.Before.Party | _ -> false) |> List.length
printfn "a hero has more or fewer things: %d" (changed |> List.filter (fun (turn, before, after) -> hero turn before <> hero turn after)).Length
// Does a later page of the story name the thing that goes?
let later =
    gone |> List.map (fun (turn, item, _) ->
        let story = pages |> List.filter (fun other -> other.Run = turn.Run && other.Story = turn.Story && other.Page.Number > turn.Page.Number)
        turn, item, story |> List.tryFind (fun other -> other.Page.Requested |> List.exists (function TransferItem(id, _) | DestroyItem(id, _) -> id = item.Id | _ -> false)))
File.WriteAllLines(report + ".mend",
    [ for turn, item, used in later do yield $"GONE | {turn.Run} {turn.Story} p{turn.Page.Number} | {item.Name} [{item.Holder}] {item.Description} | later: {used |> Option.map (fun other -> other.Page.Number, other.Page.Input)}\n   BEAT {turn.Page.Beat}"
      for turn, before, after in changed do
          for item in itemsOf before do
              match itemsOf after |> List.tryFind (fun other -> other.Id = item.Id) with
              | Some other when other.Name <> item.Name -> yield $"NAME | {turn.Run} {turn.Story} p{turn.Page.Number} | {item.Name} -> {other.Name} | {item.Holder}"
              | _ -> () ])

// Somebody whom the world has is made again and carries an id: would a name with "'s" hide that they have it (Decide.comesInstead)?
let again =
    [ for turn in pages do
          for op in turn.Page.Requested do
              match op with
              | CreateCharacter spec when (Decide.castNamesake turn.Before spec).IsSome ->
                  for name in spec.Carrying do
                      let has = turn.Before.Items.Values |> Seq.exists (fun item -> Slug.ofName item.Name = name || Id.item item.Id = name)
                      if slug.IsMatch name && has then turn, spec.Name, name
              | _ -> () ]
printfn "a cast person made again with an id that a thing has already: %d on %d pages" again.Length (again |> List.distinctBy (fun (turn, _, _) -> turn.Page.Input, turn.Page.Beat)).Length
for turn, who, name in again do printfn "   %s: %s" who name
