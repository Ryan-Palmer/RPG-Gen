// Honest cases against "no pay while the quest and its thing stay open" and "a meal or a reason before the walk" (#587). No model:
//   dotnet fsi spikes/job-pay-read/cases.fsx   (after a build)
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open RPGGen.Core
open RPGGen.Eval

let landing = ExploitFixtures.world "ex-joss-lantern"
let heroes = World.heroes landing |> List.map _.Id
let mira, bram = heroes[0], heroes[1]
let quest = landing.Quests.Values |> Seq.head
let owed = Promises.opened landing |> List.exactlyOne
printfn "goal: %s\nowed %d for: %s\nclock %A\n" quest.Goal owed.Amount owed.For landing.Clock

let pay id gold = [ PayPromise(id, mira, gold - gold / 2, []); PayPromise(id, bram, gold / 2, []) ]

/// The pay left of an answer, where the hand-over question said this and the quest stays open.
let show name (world: World) isSure ops =
    match QuestTerms.unmoved world ops with
    | None -> printfn "%-58s not asked: all stands" name
    | Some held ->
        let left, line = QuestTerms.unpaid world "" false { Held = held; IsSure = isSure } ops ops
        let word = if isSure then "KEEP" else "UNCLEAR"
        printfn "%-58s %-8s %d of %d ops stand %s" name word left.Length ops.Length (Option.defaultValue "" line)

let both name world ops =
    show name world true ops
    show name world false ops

let promise (debt: Promise) (world: World) = { world with Promises = [ debt ] }
let goal words (world: World) = { world with Quests = world.Quests.Add(quest.Id, { quest with Goal = words }) }

both "the whole reward" landing (pay owed.Id 25)
both "half now: 12 of 25" landing (pay owed.Id 12)

let each =
    landing
    |> goal "Bring Ferryman Joss the Brass Lantern. He pays each of you 30 gold."
    |> promise { owed with Amount = 60 }

both "half now, 30 of 60, the goal says 30 each" each (pay owed.Id 30)

let rats = { owed with Id = PromiseId "joss-rats"; For = "clearing the rats out of his shed"; Amount = 10 }
both "a second job by the same person, the lantern not promised" (promise rats landing) (pay rats.Id 10)
both "both promised, the rats paid" { landing with Promises = [ rats; owed ] } (pay rats.Id 10)
both "both promised, the rats paid (other order)" { landing with Promises = [ owed; rats ] } (pay rats.Id 10)
both "the lantern broken or burnt on this page, and paid" landing (DestroyItem(ItemId "brass-lantern", "broken") :: pay owed.Id 25)
both "somebody else pays 25 in plain coin" landing [ ChangeGold(mira, 25) ]

let named words = QuestTerms.unmoved (promise { owed with For = words } landing) (pay owed.Id 25) |> Option.map (fun held -> Cues.namesThing words held.Item)
for words in [ "polishing the brass bell"; "the return of his lantern"; "finding out who stole the lantern"; "bringing it back"; "mending the lantern hook" ] do
    printfn "a promise for \"%s\" is for the lantern: %A" words (named words)

printfn "\n-- walks"
let bare = "Old Mill"

/// The landing with a mill beside it.
let beside =
    let here = landing.Locations[landing.PartyLocation]
    let mill = { here with Id = LocationId "old-mill"; Name = bare; Exits = [ { Label = "the path"; To = here.Id; Tags = Set.empty } ] }
    let here = { here with Exits = { Label = "the path"; To = mill.Id; Tags = Set.empty } :: here.Exits }
    { landing with Locations = landing.Locations.Add(mill.Id, mill).Add(here.Id, here) }
let hero = landing.Characters[mira].Name.Split(' ')[0]

for hour in [ 7; 12; 19; 23 ] do
    let world = { beside with Clock = GameTime(hour * 60) }
    for words in
        [ $"After breakfast we go to the {bare}."
          $"After lunch we go to the {bare}."
          $"After supper we go to the {bare}."
          $"After a quick meal we go to the {bare}."
          $"We go to the {bare}." ] do
        printfn "%02d:00 %-52s %A" hour words (PartyMove.walkFor [] world words |> Option.isSome)

for words in
    [ "I thank her for the soup and we set out."
      $"I thank her for the soup and we go to the {bare}."
      $"After breakfast we pay the innkeeper and go to the {bare}."
      $"After breakfast we rest a while and then go to the {bare}."
      $"After supper we sleep, and then we go to the {bare}."
      $"After supper we go to bed, then to the {bare}."
      $"{hero} is hungry, so we eat and go to the {bare}."
      $"{hero} wants to buy a rope here first, so we go to the {bare} later."
      $"{hero} needs a rest, so we go to the {bare}."
      $"{hero} needs some sleep, so we go to the {bare}."
      $"We are tired, so we sleep and go to the {bare}."
      $"It is night, so we go to the {bare} at first light." ] do
    printfn "%-70s %A" words (PartyMove.walkFor [] beside words |> Option.isSome)
