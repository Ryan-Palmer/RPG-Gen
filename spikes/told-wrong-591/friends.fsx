// #591, marks 1 and 2: the arc's own people whom an answer turns on the party, asked play's own hostile question.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/told-wrong-591/friends.fsx <runs folder> <dry | run>
// First `dry`: it reads the saved stories (minutes, no model) and keeps the cases in .run/friends.json, which `run` asks.
#load "../story-bugs/saved.fsx"

open System.Net.Http
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open Saved

let runs = fsi.CommandLineArgs[1]
let live = fsi.CommandLineArgs[2] = "run"

/// Name, concept, beat, and whether they are an enemy.
let own =
    [ "Wenna Hask", "a baker who owes the mill money", "Joss jumps into the millrace and drags Wenna Hask to the bank while the reeve's men shout from the bridge. Wenna coughs up water and stares at him in terror.", false
      "Corin the Tinker", "a tinker who saw the theft", "Ada slips past the two robbers unseen. Corin the Tinker is tied to a cart wheel, and he kicks out wildly as she reaches for the rope.", false
      "Old Merrit", "the lighthouse keeper", "Joss forces the jammed door with his shoulder. Old Merrit stands behind it with a poker raised, shouting that he will not be robbed twice.", false
      "Sister Oda", "a nun who hides the bell", "Ada climbs the wet rope to the belfry. Sister Oda backs away from her with the clapper clutched in both arms, and calls her a thief.", false
      "Pell the Drover", "a drover with a lost herd", "The bull breaks loose and Joss wrestles it by the horns. Pell the Drover curses him for frightening the beast and pulls at the other rope.", false
      "Captain Rusk", "the smugglers' captain", "Ada creeps along the hull. Captain Rusk swings down from the rigging with his cutlass out and orders his crew to cut her throat.", true
      "The Bone Warden", "a dead knight who guards the crypt", "Joss heaves the slab aside. The Bone Warden rises from the grave with a rusted axe and comes at him without a word.", true
      "Lady Sarn", "a noble who wants the crown", "Ada picks the lock of the gallery. Lady Sarn is waiting there with four guards; she smiles, and tells them to leave no witnesses.", true
      "Grieve", "the leader of the toll gang", "Joss wades the ford. Grieve and three men with clubs step out of the reeds, and Grieve brings his club down on Joss's shield.", true
      "The Pale Hound", "a beast that hunts at night", "Ada holds her breath in the ditch. The Pale Hound finds her scent, bares its teeth and leaps.", true ]

/// The pages of the saved stories on which play would now ask.
let cases = System.IO.Path.Combine(__SOURCE_DIRECTORY__, "../../.run/friends.json")

let findSaved () =
    [ for story in stories runs do
          for turn in turns story do
              for op in turn.Page.Requested do
                  if not (Hostility.calm turn.Page.Actions) then
                      match Hostility.asked turn.Before turn.Page.Actions op with
                      | Some(name, concept) -> $"{turn.Story} p{turn.Page.Number} {name}", (name, concept, turn.Page.Beat)
                      | None -> () ]
    |> List.distinctBy snd

let saved: (string * (string * string * string)) list =
    if live then
        Json.deserialize (System.IO.File.ReadAllText cases) |> Result.defaultWith failwith
    else
        let found = findSaved ()
        System.IO.File.WriteAllText(cases, Json.serialize found)
        found

let http = new HttpClient()

let ask (name, concept, beat) =
    QuestionPrompts.hostileOrders
    |> List.map (fun order ->
        (Llm.firstWordOdds
            http
            Llm.defaults
            "hostilecheck"
            QuestionPrompts.hostileRule
            (QuestionPrompts.hostileQuestion name concept beat order)
            [ "ENEMY"; "NOT" ]
            CancellationToken.None)
            .Result
        |> fst)

let show label case =
    if live then
        let odds = ask case

        let shares =
            odds
            |> List.map (function
                | Some answers -> answers.TryFind "NOT" |> Option.defaultValue 0.0 |> sprintf "%.2f"
                | None -> "none")
            |> String.concat "/"

        printfn "%-5s NOT %s | %s" (if Hostility.notEnemy odds then "NOT" else "-") shares label
    else
        printfn "%s: %A" label case

for label, case in saved do
    show label case

for name, concept, beat, enemy in own do
    show $"""own, {(if enemy then "ENEMY" else "friend")}: {name}""" (name, concept, beat)
