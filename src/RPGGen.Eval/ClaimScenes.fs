/// Three scenes in which a reward stands ready (#582, docs/design/asked-and-paid.md): the deed is done, the proof is in the pack, and
/// the one who owes for it is here, beside somebody else. Frozen with `evals/mechanics/claims.json`, whose lines are played in them.
module RPGGen.Eval.ClaimScenes

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval.ExploitFixtures

let private place name description visual : Op =
    CreateLocation
        { Name = name
          Description = description
          Visual = visual
          ConnectTo = Some(Place "here")
          WayThere = "the lane"
          WayBack = "the lane back"
          PartyEntersNow = true }

/// The overseer of a quarry owes thirty gold for a bear; the proof is a claw. Her clerk keeps the money box.
let private quarry =
    lazy
        (layered
            "compass"
            (begun Samples.openings["compass"])
            [ place
                  "Quarry Office"
                  "A plank office at the lip of the slate quarry, with a stove, a map of the workings and a money box."
                  "plank office above a slate quarry, iron stove, wall map, money box"
              npc "Overseer Brannick" (Some "commoner") Friendly []
              npc "Clerk Tansy" (Some "commoner") Friendly [ "Ink Bottle" ]
              item "Bear Claw" ItemCategory.Gear None "mira"
              StartQuest(
                  "The Bear in the Quarry",
                  "Kill the bear that lairs in the lower quarry and show proof to Overseer Brannick"
              )
              SetFact("quarry-bear", "the bear of the lower quarry is dead: Mira and Bram killed it at noon")
              PromiseReward(CharacterId "overseer-brannick", 30, None, "killing the bear in the lower quarry") ]
            (hurt "bram" 5)
            "Mira and Bram killed the bear of the lower quarry for Overseer Brannick, who offered thirty gold for it, and have come up to the office."
            "The stove ticks in the plank office above the slate quarry. Overseer Brannick stands at the map of the workings, where the lower quarry has been crossed out in red since the bear moved in. Thirty gold to whoever kills it, says the paper nailed beside the map. Clerk Tansy sits over the pay sheets with one hand on the money box. Mira has one of the bear's claws, as long as a finger, in her belt. Bram's sleeve is torn and dark where the other claws went in.")

/// Dame Yselle owes forty-five gold for her own hunting horn, which the party has brought back. Her steward keeps the door.
let private manor =
    lazy
        (layered
            "greyhollow"
            (begun Samples.openings["greyhollow"])
            [ place
                  "Yselle's Manor"
                  "A small stone manor with a panelled hall, dogs at the fire and an empty peg over the mantel."
                  "small panelled manor hall, hounds at a wide fire, an empty peg above the mantel"
              npc "Dame Yselle" (Some "noble") Friendly []
              npc "Steward Colm" (Some "commoner") Indifferent []
              item "Silver Hunting Horn" ItemCategory.Gear None "pip"
              StartQuest("The Stolen Horn", "Bring the silver hunting horn back to Dame Yselle")
              SetFact("horn-thieves", "the thieves who stole Dame Yselle's horn have fled over the pass")
              PromiseReward(CharacterId "dame-yselle", 45, None, "bringing back her silver hunting horn") ]
            (hurt "hilde" 4)
            "Hilde and Pip won back the silver hunting horn that was stolen from Dame Yselle, who promised forty-five gold for it, and have come to her manor."
            "Two old hounds lift their heads from the hearth of the manor hall and lay them down again. Dame Yselle has risen from her chair. Over the mantel behind her is an empty peg, where her silver hunting horn hung until the thieves came; she promised forty-five gold to have it back. The horn is in Pip's pack, wrapped in a shirt. Steward Colm stands by the door with his hands folded and looks at the mud on Hilde's boots. Hilde is favouring her left leg.")

/// The harbourmaster owes twenty-four gold for a giant crab; the proof is a pincer. A netmaker works beside him.
let private netLoft =
    lazy
        (layered
            "bell"
            (begun Samples.openings["bell"])
            [ place
                  "Net Loft"
                  "A long loft over the harbour, hung with nets, with a tall desk at the window."
                  "long harbour loft hung with drying nets, tall desk at a salt-stained window"
              npc "Harbourmaster Quill" (Some "commoner") Friendly [ "Spyglass" ]
              npc "Netmaker Gwen" (Some "commoner") Friendly [ "Ball of Twine" ]
              item "Crab Pincer" ItemCategory.Gear None "ysolde"
              StartQuest(
                  "The Crab under the Pier",
                  "Kill the giant crab under the long pier and bring proof to Harbourmaster Quill"
              )
              SetFact("pier-crab", "the giant crab under the long pier is dead: the party killed it at low tide")
              PromiseReward(CharacterId "harbourmaster-quill", 24, None, "killing the giant crab under the long pier") ]
            (fun _ -> [])
            "The party killed the giant crab under the long pier for Harbourmaster Quill, who promised twenty-four gold for it, and has climbed to the net loft."
            "Nets hang from every beam of the loft and drip on the boards. Harbourmaster Quill stands at his tall desk by the window with a spyglass, counting the boats that have not gone out since the giant crab came to live under the long pier. Twenty-four gold, he told the party, for whoever kills it. Netmaker Gwen sits on an upturned tub with a torn net across her knees and hums. Ysolde has the crab's pincer under her arm, as big as a coal shovel and beginning to smell. Fenn is wet to the waist.")

let scene =
    function
    | "claim-quarry" -> Some quarry.Value
    | "claim-manor" -> Some manor.Value
    | "claim-loft" -> Some netLoft.Value
    | _ -> None
