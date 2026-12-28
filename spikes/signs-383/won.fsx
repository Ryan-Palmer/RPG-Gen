// What a won look is given (#383): turn pages off fights where one of the party won a look, with what the state held before
// the page. No model.
//   dotnet build src/RPGGen.Eval; dotnet fsi spikes/signs-383/won.fsx <runs folder> <out folder> <first run stamp>
// Writes all.tsv (every such page, one for each player's line), sample.tsv (the pages drawn for readers) and packet-<n>.md
// (story text: keep it in .run).
#load "../story-bugs/saved.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine

let runs, out, first = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]
let looks = set [ Perception; Investigation; Survival ]
let rolled isWanted (turn: Saved.Turn) =
    turn.Page.Rolls
    |> List.exists (function
        | Checked(who, SkillCheck skill, _, _, isWon) -> isWon = isWanted && looks.Contains skill && List.contains who turn.Before.Party
        | _ -> false)

let pages =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> String.CompareOrdinal(run, first) > 0)
    |> Seq.collect Saved.turns
    |> Seq.filter (fun turn -> turn.Page.Round.IsNone && turn.Before.Combat.IsNone && rolled true turn && not (String.IsNullOrWhiteSpace turn.Page.Input))
    |> List.ofSeq

let distinct = pages |> List.distinctBy _.Page.Input

let held (turn: Saved.Turn) =
    let world, number = turn.Before, turn.Page.Number
    let seen = PlayersView.seen turn.Earlier "" world
    let here = world.PartyLocation
    let flag name isSo = if isSo then name else "-"
    [ flag "clue" (not (Notebook.cluesOnOffer world number).IsEmpty)
      flag "found" (turn.After.Notebook.Secrets |> List.exists (fun secret -> secret.Clues |> List.exists (fun clue -> clue.FoundOn = Some number)))
      flag "way" (turn.Page.Events |> List.exists _.IsWayFound)
      flag "event" (not (StoryArc.atParty world).IsEmpty)
      flag "thing" (World.itemsAt here world |> List.exists (fun item -> not (PlayersView.showsItem seen item.Id)))
      flag "exit" (world.Locations[here].Exits |> List.exists (PlayersView.showsExit seen here >> not))
      flag "earned" (not (Notebook.waiting world).IsEmpty)
      string ((PlayersView.present world |> List.length) - world.Party.Length)
      flag "lost" (rolled false turn)
      flag "made" (turn.Page.Events |> List.exists _.IsCharacterCreated)
      flag "came" (turn.Page.Events |> List.exists (function CharacterMoved(who, place) -> place = turn.After.PartyLocation && not (List.contains who world.Party) | _ -> false)) ]

let row (id, turn: Saved.Turn) = String.concat "\t" ([ id; turn.Run; turn.Story; string turn.Page.Number ] @ held turn)
let isOffered (turn: Saved.Turn) = not (Notebook.cluesOnOffer turn.Before turn.Page.Number).IsEmpty

let shuffled = Array.ofList distinct
Random(3831).Shuffle shuffled
let named = shuffled |> List.ofArray |> List.mapi (fun index turn -> $"W{index + 1:D4}", turn)
File.WriteAllLines($"{out}/all.tsv", named |> List.map row)
let offered, bare = named |> List.partition (snd >> isOffered)
let sample = (List.truncate 120 offered @ List.truncate 120 bare) |> List.sortBy fst
File.WriteAllLines($"{out}/sample.tsv", sample |> List.map row)

let packet (id: string, turn: Saved.Turn) =
    let world = turn.Before
    let nameOf (who: CharacterId) = world.Characters[who].Name
    let place = world.Locations[world.PartyLocation]
    let last = (List.last turn.Earlier).Narration.Trim()
    let summaries = turn.Earlier |> List.rev |> List.truncate 5 |> List.rev |> List.map (fun page -> $"- p{page.Number}: {page.Summary}")
    let present = PlayersView.present world |> List.filter (fun person -> not (List.contains person.Id world.Party))
    let others =
        world.Characters.Values
        |> Seq.filter (fun person -> person.Life <> Dead && person.Location <> world.PartyLocation && not (List.contains person.Id world.Party))
        |> Seq.map (fun person -> $"{person.Name} ({person.Concept}; at {World.placeName world person.Location})")
        |> List.ofSeq
    let plan =
        [ match world.Arc with
          | Some arc -> for one in arc.Cast do if one.Bound.IsNone && not one.Kind.IsCastPlace then $"{one.Name} ({one.Role})"
          | None -> () ]
    let secrets =
        [ for secret in world.Notebook.Secrets do
              if secret.EarnedOn.IsNone then
                  let clues = secret.Clues |> List.filter _.FoundOn.IsNone |> List.map _.Text
                  yield $"""{secret.Truth} Clues not yet found: {String.concat " / " clues}""" ]
    let rolls = Slice.rolls world turn.Page.Rolls
    let list (items: string list) = if items.IsEmpty then "none" else String.concat "; " items
    String.concat
        "\n"
        [ $"## {id}"
          $"Heroes: {world.Party |> List.map nameOf |> list}"
          $"They are at: {place.Name} ({place.Description})"
          $"With them there: {present |> List.map (fun person -> person.Name) |> list}"
          "The story so far:"
          yield! summaries
          $"The page before ends: …{last.Substring(max 0 (last.Length - 500))}"
          $"THE PLAYER WRITES: {turn.Page.Input}"
          $"THE DICE: {rolls}"
          $"WHAT CAME OF IT: {turn.Page.Beat}"
          $"THE GAME'S OWN LIST. L (elsewhere in the world): {list others}"
          $"P (in the plan, not yet met): {list plan}"
          $"S (secrets and clues): {list secrets}"
          "" ]
for index, part in sample |> List.splitInto 6 |> List.indexed do
    File.WriteAllText($"{out}/packet-{index + 1}.md", part |> List.map packet |> String.concat "\n")
printfn $"{pages.Length} pages, {distinct.Length} different lines, {offered.Length} with a clue on offer, {sample.Length} drawn"
