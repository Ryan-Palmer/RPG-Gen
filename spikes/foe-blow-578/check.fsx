// #578, no model: the built rule (`Blow.isBlow`) on the labelled sets and on every saved page. Usage, after a build: dotnet fsi check.fsx
// 1. unseen.tsv and the counted reasons, each on its own page (hard.tsv is in BlowTests). 2. Refused pages: would the plot
// step ask about that foe after the page without the blow (`Dangers.question`)?
#load "../story-bugs/saved.fsx"
open System.IO
open System.Collections.Generic
open RPGGen.Core
open RPGGen.Eval
let folder = __SOURCE_DIRECTORY__
let read name = File.ReadAllLines(Path.Combine(folder, name)) |> Array.map (fun line -> let cells = line.TrimEnd().Split(char 9) in cells[0], cells[1], cells[2])
let kinds = [ Bludgeoning; Piercing; Slashing; Fire; Cold; Poison; Acid; Necrotic ] |> List.map (fun kind -> string kind, kind) |> Map.ofList
let unseen = read "unseen.tsv" |> Array.map (fun (label, kind, reason) -> (kind, reason), label) |> Map.ofArray
// The hand labels of the first count, as count.fsx has them.
let no = System.Text.RegularExpressions.Regex(@"^(recoil|hit the|hit st|struck head|slipped|striking the marble|silt|heavy chest|struck stone|struck by a flying|the gondola|the oily|the violent|the blackened|stone shards|magical|arcane|impact with|slamming|smashed|fell|fall|tumbl|slid|stumb|scrape|cold|freez|collision|hard)")
let yes = System.Text.RegularExpressions.Regex(@"strike|attack|ambush|arrow|bolt|blade|bite|wolf|club|scimitar|spear|cudgel|baton|dagger|blow from|charge|pistol|thrown by|stone throw|creature|courier|dockworker|lurker")
let counted (reason: string) = let reason = reason.ToLowerInvariant() in if not (no.IsMatch reason) && yes.IsMatch reason then "BLOW" else "HAZARD"
let seen = HashSet<string>()
// Only the runs that hold such an op: the others take minutes to read and add nothing.
let withDamage =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let path = Path.Combine(folder, "pages.jsonl")
          if File.Exists path && (File.ReadLines path |> Seq.exists _.Contains("\"Damage\":")) then
              match StoryJudge.readStories folder with
              | Ok found -> for story in found do Path.GetFileName folder, story
              | Error _ -> () ]
let rows =
    [ for run, story in withDamage do
          for turn in Saved.turns (run, story) do
              if seen.Add(string turn.Page.Number + turn.Page.Narration) then
                  let first = turn.Page.FirstOps |> Option.defaultValue []
                  for index, op in List.indexed (turn.Page.Requested @ first) do
                      match op with
                      | Damage(who, reason, _, kind) when List.contains who turn.Before.Party ->
                          let stood = turn.Page.Events |> List.exists (function Damaged(hurt, _, _, why, _) -> hurt = who && why = reason | _ -> false)
                          let quiet = turn.Page.Round.IsNone && turn.Before.Combat.IsNone
                          let clean = reason.Replace("\t", " ").Replace("\n", " ")
                          let isFirst = index >= turn.Page.Requested.Length
                          // The rule on its own: a fight's page as if there were none.
                          let world = { turn.After with Combat = None }
                          let striker = if Blow.isBlow world who reason then Some() else None
                          match unseen.TryFind(string kind, clean) with
                          | Some label -> "unseen", label, turn, who, reason, striker
                          | None when stood && quiet && not isFirst -> "counted", counted reason, turn, who, reason, striker
                          | None -> ()
                      | _ -> () ]
for set in [ "unseen"; "counted" ] do
    let mine = rows |> List.filter (fun (name, _, _, _, _, _) -> name = set)
    for label in [ "BLOW"; "HAZARD" ] do
        let these = mine |> List.filter (fun (_, given, _, _, _, _) -> given = label)
        let found = these |> List.filter (fun (_, _, _, _, _, striker) -> striker.IsSome)
        printfn "%s %s: refused %d of %d" set label found.Length these.Length
        if label = "HAZARD" then for _, _, _, _, reason, _ in found do printfn "   WRONG: %s" reason
        else printfn "   missed: %s" (these |> List.filter (fun (_, _, _, _, _, striker) -> striker.IsNone) |> List.map (fun (_, _, _, _, reason, _) -> reason) |> List.distinct |> String.concat " | ")
printfn "-- the question after the page without the blow"
let asked =
    [ for set, label, turn, who, reason, striker in rows do
          match striker with
          | Some() when set = "counted" && label = "BLOW" ->
              // The question is asked with the notebook as it was before this page's plot step. Without the blow: neither its hurt nor what followed from it.
              let events =
                  turn.Page.Events
                  |> List.filter (function
                      | Damaged(hurt, _, _, why, _) -> not (hurt = who && why = reason)
                      | LifeChanged(hurt, (Down | Dead)) | ConditionAdded(hurt, (Unconscious | Prone), _) | DeathSaveRolled(hurt, _) -> hurt <> who
                      | _ -> true)
              let pages = turn.Earlier @ [ { turn.Page with Events = events; Plotted = None } ]
              let world = Evolve.ofPages pages
              let there = Encounter.foesAt world world.PartyLocation
              let answer =
                  match Dangers.question pages with
                  | Some(Dangers.Threatens _) -> "asked: does a foe there threaten"
                  | Some(Dangers.Answered _) -> "a danger is on already: was it answered"
                  | None ->
                      if not (there |> List.exists Dangers.mayThreaten) then "none: nobody there is Hostile and able"
                      elif world.Combat.IsSome || (turn.Earlier |> List.rev |> List.truncate 2 |> List.exists _.Round.IsSome) then "none: a fight was on lately"
                      elif Dangers.heroDown world then "none: a hero is down"
                      elif world.Notebook.Danger |> Option.exists _.Stage.IsOver then "none: a danger ended here within three pages"
                      elif World.isAtOpenJob world || StoryArc.closing world then "none: an open job, or the book closes"
                      else "none: too strong, one of the cast, or a safe place"
              turn.Run, turn, reason, answer
          | _ -> () ]
let tell title chosen = printfn "%s (%d): %A" title (List.length chosen) (chosen |> List.countBy (fun (_, _, _, answer) -> answer) |> List.sortByDescending snd)
tell "all" asked
tell "since 24 December" (asked |> List.filter (fun (run, _, _, _) -> run >= "20261224"))
tell "since #570" (asked |> List.filter (fun (run, _, _, _) -> run >= "20261228-0450"))
for run, turn, reason, answer in asked do if run >= "20261224" then printfn "  %s %s p%d %s: %s" run turn.Story turn.Page.Number reason answer
