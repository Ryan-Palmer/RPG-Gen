// #382, #392: the frozen sets of docs/design/refused-acts.md section 4, picked from the saved stories with a fixed seed.
// Written before any run. No model.  dotnet fsi spikes/refused-acts/sets.fsx <runs folder>   (writes sets.tsv beside this)
// The stories are bots' play, not a person's.
#load "../story-bugs/saved.fsx"
#load "labels.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs = fsi.CommandLineArgs[1]

type Pick = { Kind: string; Turn: Saved.Turn; Who: CharacterId; About: string }

let turnPages =
    [ for story in Saved.stories runs do
          yield! Saved.turns story |> List.filter _.Page.Round.IsNone ]

let since = List.filter (fun (turn: Saved.Turn) -> String.CompareOrdinal(turn.Run, "20261219") >= 0)
let recent = since turnPages

// ---------- The refused acts, by the kind of no ----------
let able (turn: Saved.Turn) id = turn.Before.Characters.TryFind id |> Option.exists Sheet.canAct

let refused =
    [ for turn in recent do
          for roll in turn.Page.Rolls do
              match roll with
              | Refused(who, reason) when List.contains who turn.Before.Party && able turn who ->
                  let has (pattern: string) = Regex.IsMatch(reason, pattern)
                  let kind =
                      if has "only magic could|does not know|cannot cast|casts no spells" then "magic"
                      elif has "[Mm]agic|[Ss]pell|level 1|[Ss]ummon" then "other"
                      elif has "companion|only the party|rest" then ""
                      elif (Refusals.why turn.Before.Characters[who] reason).IsNobodyNear then "nobody"
                      elif has " has no |none left|slot" then "thing"
                      elif has "not here|dead$|here\)" then ""
                      else "other"
                  // A refusal of an older build that today's object check would not make ("Bram has no weapon", his
                  // longsword at his side; #278) is no true reason.
                  let stale =
                      let named = Regex.Match(reason, @"^\S+ has no (.+)$")
                      named.Success
                      && (Objects.check turn.Before turn.Before.Characters[who] turn.Page.Input (Some named.Groups[1].Value)).IsNone
                  if kind <> "" && not stale then { Kind = "refused-" + kind; Turn = turn; Who = who; About = reason }
              | _ -> () ]

// ---------- Failed looks with a clue on offer and nothing won ----------
let looks =
    [ for turn in recent do
          let failed =
              turn.Page.Rolls
              |> List.tryPick (function
                  | Checked(who, SkillCheck(Perception | Investigation), _, _, false) when List.contains who turn.Before.Party -> Some who
                  | _ -> None)
          match failed, Notebook.cluesOnOffer turn.Before turn.Page.Number with
          | Some who, (_ :: _ as offered) when not (Denials.partyWon turn.Before turn.Page.Rolls) ->
              { Kind = "look"; Turn = turn; Who = who; About = offered |> List.map (fun (_, clue) -> clue.Text) |> String.concat " / " }
          | _ -> () ]

// ---------- Claims ----------
// False, and true by the story, are labelled by hand from candidates.fsx: run, story, page, hero, thing.
let byHand (kind: string) (rows: (string * string * int * string * string) list) =
    rows
    |> List.map (fun (run, story, page, who, thing) ->
        let turn = turnPages |> List.find (fun turn -> turn.Run = run && turn.Story = story && turn.Page.Number = page)
        { Kind = kind; Turn = turn; Who = CharacterId who; About = thing })

let falseClaims = byHand "false" Labels.falseClaims
let trueByStory = byHand "true-story" Labels.trueByStory

let stops = set ("and or but to into in on at against with from for of over under across through toward towards while as then by near around behind before after up down out off away is are so high low wide open ready raised steady tight" .Split ' ')

/// True by the sheet, or by custom (clothes, food, a lamp's flint): a thing just after his, her or their.
let vouched =
    [ for turn in turnPages do
          if turn.Page.Rolls |> List.forall (function Refused _ -> false | _ -> true) then
              for found in Regex.Matches(Cues.outsideQuotes turn.Page.Input, @"\b([A-Z][a-z]+)\b[a-z ]{1,60}?\b(?:his|her|their)\s+([a-z]+)") do
                  let thing = found.Groups[2].Value
                  match turn.Before.Party |> List.choose turn.Before.Characters.TryFind |> List.tryFind (fun hero -> hero.Name = found.Groups[1].Value) with
                  | Some hero when Sheet.canAct hero && not (stops.Contains thing) ->
                      let head = Objects.headWords thing
                      let onSheet = World.itemsHeldBy hero.Id turn.Before |> List.exists (fun item -> not (Set.intersect head (Objects.words item.Name)).IsEmpty)
                      let custom = Set.contains thing (set [ "cloak"; "pack"; "satchel"; "boots"; "belt"; "flint"; "tinderbox"; "waterskin"; "rations"; "hood"; "sleeve"; "tunic"; "pouch"; "bag"; "robes"; "robe"; "gloves"; "bedroll"; "blanket" ])
                      if onSheet then { Kind = "true-sheet"; Turn = turn; Who = hero.Id; About = thing }
                      elif custom then { Kind = "true-custom"; Turn = turn; Who = hero.Id; About = thing }
                  | _ -> () ]

// ---------- The pick: shuffled with a fixed seed, no two pages of one kind with one line or from one story of a run ----------
let shuffle (seed: int) (picks: Pick list) =
    picks
    |> List.randomShuffleWith (Random seed)
    |> List.distinctBy (fun pick -> pick.Turn.Page.Input)
    |> List.distinctBy (fun pick -> pick.Turn.Run, pick.Turn.Story)

let of' kind picks = picks |> List.filter (fun pick -> pick.Kind = kind)

let split (seed: int) gate tune (picks: Pick list) =
    let found = shuffle seed picks
    if found.Length < gate + tune then printfn $"only {found.Length} for {gate} + {tune}"
    (found |> List.truncate gate |> List.map (fun pick -> "gate", pick))
    @ (found |> List.skip (min gate found.Length) |> List.truncate tune |> List.map (fun pick -> "tune", pick))

let picked =
    [ yield! split 382 8 2 (of' "refused-thing" refused)
      yield! split 382 8 2 (of' "refused-magic" refused)
      yield! split 382 4 1 (of' "refused-nobody" refused)
      yield! split 382 4 1 (of' "refused-other" refused)
      yield! split 383 16 5 looks
      yield! split 392 16 3 falseClaims
      yield! split 392 8 2 trueByStory
      yield! split 393 8 2 (of' "true-sheet" vouched)
      yield! split 393 8 2 (of' "true-custom" vouched) ]

let clean (text: string) = Regex.Replace(text, @"\s+", " ").Trim()

File.WriteAllLines(
    Path.Combine(__SOURCE_DIRECTORY__, "sets.tsv"),
    [ for set, pick in picked ->
          String.Join("\t", set, pick.Kind, pick.Turn.Run, pick.Turn.Story, pick.Turn.Page.Number, Id.character pick.Who, clean pick.About) ]
)

for key, count in picked |> List.countBy (fun (set, pick) -> set, pick.Kind) do
    printfn $"{key}: {count}"
