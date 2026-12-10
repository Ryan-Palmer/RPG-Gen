/// Schema probe (Phase 1, advisor's "run first"): can Gemma follow the full Resolution schema
/// (about 31 op cases, nested unions, id enums) for a world with about 30 ids? Measures validity and latency.
module RPGGen.Eval.Probe

open System
open System.Net.Http
open System.Threading
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let ids: Schema.Ids =
    { Schema.Ids.Empty with
        Characters = [ "mira"; "bram"; "old-tam"; "sister-ysolde"; "gorrik"; "wolf"; "wolf-2"; "the-reeve" ]
        Items =
            [ "rope"
              "shortsword"
              "longsword"
              "shield"
              "lantern"
              "iron-key"
              "silver-compass"
              "healing-potion"
              "thieves-tools"
              "bread" ]
        Locations =
            [ "cliff-foot"
              "ledge-cave"
              "ferry-landing"
              "mill"
              "chapel"
              "reeves-hall"
              "forest-road"
              "gorge-bridge" ]
        Quests = [ "find-the-compass"; "the-missing-ferryman"; "chapel-bells"; "wolf-winter" ] }

let state =
    """Party: mira (Mira, halfling rogue, level 2, HP 14/16, carries rope, shortsword, thieves-tools, iron-key)
 and bram (Bram, human fighter, level 2, HP 20/22, carries longsword, shield, lantern).
Location: cliff-foot (The Cliff Foot). Exits: up the slick rock -> ledge-cave; the shore path -> ferry-landing.
Here: old-tam (Old Tam, ferryman, friendly), wolf and wolf-2 (grey wolves, hostile, at the treeline).
Other places: mill, chapel, reeves-hall, forest-road, gorge-bridge. Other people: sister-ysolde (chapel), gorrik (mill), the-reeve (reeves-hall).
Items elsewhere: silver-compass (in ledge-cave, inside a chest), healing-potion (held by sister-ysolde), bread (held by old-tam).
Quests: find-the-compass (active), the-missing-ferryman (active), chapel-bells (active), wolf-winter (active).
Time: day 1, 17:40. Weather: cold rain."""

let instructions =
    """You are the rules-keeper of an illustrated D&D storybook. Given the state, the party's action and the dice
result, decide what happens and list the state changes as ops. Code has already rolled the dice: respect the
result (a failure fails). Use only ids that exist. Ops:
CreateCharacter / CreateItem / CreateLocation for new things (placement Here = the party's location).
MoveParty, MoveCharacter (NPCs only), TransferItem, DestroyItem, Damage (hazards other than falls: Nuisance or Deadly), Fall (who, feet),
Heal, AddCondition / RemoveCondition (SRD conditions), AddExhaustion, SetAttitude, SetTag / RemoveTag,
SetFact, AddLore, StartQuest / UpdateQuest / CompleteQuest / FailQuest, AdvanceTime (minutes), SetWeather,
AwardXp (Low / Moderate / High, for real achievements), Equip / Unequip, SpendResource, ChangeGold (copper),
UpdateDescription. Use as few ops as the story needs; an empty list is fine.
Beat: two or three plain sentences saying what happened. Summary: one sentence. Illustration.Shot: one line
saying who does what, where, from what angle."""

let situations =
    [ "Mira climbs the slick cliff to the ledge. Athletics DC 15: rolled 9, failure."
      "Mira climbs the slick cliff to the ledge. Athletics DC 15: rolled 18, success."
      "Bram asks Old Tam what happened to the missing ferryman. No roll."
      "Mira picks the lock of the chest in the cave... (they are still at the cliff foot) No roll: impossible here."
      "Bram throws the bread to the wolves to distract them. Animal Handling DC 15: rolled 16, success."
      "The party follows the shore path to the ferry landing. No roll."
      "Mira searches the rocks at the cliff foot for anything useful. Investigation DC 10: rolled 14, success."
      "Bram buys Old Tam's bread for two silver pieces. No roll."
      "The party makes camp and rests for the night. Long rest."
      "Mira tries to persuade Old Tam to row them across the river tonight, in the storm. Persuasion DC 20: rolled 11, failure." ]

let run () =
    task {
        use http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
        let client = Llm.chatClient http Llm.defaults
        let resolver = Llm.agent client "resolver" instructions 0.4f
        let schema = Schema.forType<Resolution> ids
        printfn "schema: %d chars, %d op cases" schema.Length (Schema.casesWithIds<Op> ids).Length
        // One situation at a time, in order (one model); true for each valid Resolution.
        let! valid =
            TaskSeq.ofList (List.indexed situations)
            |> TaskSeq.mapAsync (fun (index, situation) ->
                task {
                    let prompt = $"STATE\n{state}\n\nACTION AND RESULT\n{situation}"

                    let! result, raw, call =
                        Llm.runJson<Resolution> resolver "Resolution" schema prompt CancellationToken.None

                    match result with
                    | Ok resolution ->
                        printfn
                            "#%d ok %.1fs in=%A out=%A ops=%d  %s"
                            index
                            call.Seconds
                            call.InputTokens
                            call.OutputTokens
                            resolution.Ops.Length
                            (String.Join("; ", resolution.Ops |> List.map Json.serialize))

                        printfn "    beat: %s" resolution.Beat
                        return true
                    | Error error ->
                        printfn "#%d FAILED %.1fs: %s\n    raw: %s" index call.Seconds (error.Split('\n')[0]) raw
                        return false
                })
            |> TaskSeq.toListAsync

        let ok = valid |> List.filter id |> List.length
        printfn "valid %d/%d" ok situations.Length
        return if ok = situations.Length then 0 else 1
    }
