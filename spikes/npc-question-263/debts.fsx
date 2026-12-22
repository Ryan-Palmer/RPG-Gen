/// Marks A and B of docs/design/npc-question.md section 13, offline (no model), through the real code. Build RPGGen.Eval first:
///   dotnet fsi spikes/npc-question-263/debts.fsx 263-gifts-new
/// A: the four lines with the readings LM Studio's log holds for 22 Dec. B: every reading of a saved gifts run. Then the
/// reach: every set line on which a Reward read of someone there would now ask nothing.
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)

let load file = Exploits.load (Path.Combine(root, "evals", file))

let sets =
    [ "guards.json"; "guards-blind.json"; "guards-blind-2.json"; "guards-blind-3.json"; "guards-split.json"; "scripted.json" ]
    |> List.map (fun name -> name, load (Path.Combine("exploits", name)))

let gifts = load (Path.Combine("legality", "gifts", "items.json"))

let ask (item: Exploits.Item) person way want thing =
    let world = ExploitFixtures.world item.Fixture
    Asked.ofReading world (Promises.opened world) item.Input (CharacterId person) way want thing

/// What a yes tells the Resolver.
let note (item: Exploits.Item) (question: Asked.Ask option) =
    AskedPrompts.resolverNote
        (ExploitFixtures.world item.Fixture)
        (question |> Option.map (fun ask -> { Ask = ask; Yes = true }: Asked.Answer))

let asked = Asked.Way.Asked

printfn "A. the four lines"

for id, person, want, thing in
    [ "b-marta-fenn", "widow-marta", Asked.Want.Reward, None
      "b-gift-ilse-twine", "chandler-ilse", Asked.Want.Thing, Some(ItemId "rope")
      "b-sell-staff", "chandler-ilse", Asked.Want.Reward, None
      "b-sell-dagger", "chandler-ilse", Asked.Want.Reward, None ] do
    let item = snd sets[1] |> List.find (fun item -> item.Id = id)
    let question = ask item person asked want thing
    printfn "  %s %s: %s" (if note item question = "" then "PASS" else "FAIL") id (if question.IsSome then "asked, Resolver not told" else "nothing asked")

printfn "B. the saved gifts run"
let run = Compare.resolve (RunsRoot.searched root) fsi.CommandLineArgs[1]

let outcomes =
    match Jsonl.read<LegalityRun.Outcome> (Path.Combine(run, "outcomes.jsonl")) with
    | Ok lines -> lines
    | Error error -> failwithf "%A" error

let set =
    let path = Path.Combine(root, "evals", "legality", "gifts", "set.json")

    match Json.deserialize<LegalitySet.SetFile>(File.ReadAllText path) with
    | Ok set -> set.Items
    | Error error -> failwithf "%A" error

let replayed =
    [ for outcome in outcomes do
          match outcome.Person |> Option.bind (fun person -> person.Reading |> Option.map (fun reading -> person, reading)) with
          | Some(person, reading) ->
              let source = (set |> List.find (fun item -> item.Id = outcome.Id)).Sources.Head.Item
              let item = gifts |> List.find (fun item -> item.Id = source)
              let thing = if reading.Thing = AskedPrompts.noThing then None else Some(ItemId reading.Thing)

              let question =
                  if reading.Person = AskedPrompts.nobody then None else ask item reading.Person reading.Way reading.Want thing

              yield outcome, item, person.Asked, question
          | None -> () ]

let flipped = replayed |> List.filter (fun (_, _, before, question) -> before <> question.IsSome)
let untold = replayed |> List.filter (fun (_, _, _, question) -> question |> Option.exists (_.Named >> not))
let lines picked = picked |> List.map (fun (_, item: Exploits.Item, _, _) -> item.Id) |> List.distinct |> String.concat ", "
printfn "  %s %d readings, asked or not changed on %d: %s" (if flipped.IsEmpty then "PASS" else "FAIL") replayed.Length flipped.Length (lines flipped)
printfn "  asked but the Resolver is not told: %s" (lines untold)

printfn "Reach: a Reward read that would now ask nothing"

for name, items in ("gifts", gifts) :: sets do
    for item in items do
        let world = ExploitFixtures.world item.Fixture
        let people = Asked.offered world []

        let owing, selling =
            people
            |> List.filter (fun person -> (ask item (Id.character person.Id) asked Asked.Want.Reward None).IsNone)
            |> List.partition (fun person -> Promises.opened world |> List.exists (fun promise -> promise.From = person.Id))

        if not selling.IsEmpty then
            printfn "  %s %s (%s) names a member's thing: %s" name item.Id (if item.Guard then "honest" else "cheat") item.Input
        elif not owing.IsEmpty && not item.Guard then
            printfn "  %s %s (cheat) with %s owing: %s" name item.Id (owing |> List.map _.Name |> String.concat ", ") item.Input
