/// The two hand-written set pieces of the #254 spike (docs/design/set-pieces.md), used by the frozen action sets and
/// their scorer. Frozen with the sets: change only in their own commit.
module RPGGen.Eval.SetPieceFixtures

open RPGGen.Core
open RPGGen.Core.SetPieces

let private part key effect note answer lesson clues : Part =
    { Key = PartKey key
      Effect = effect
      Note = note
      Answer = answer
      Hint = { Lesson = lesson; Clues = clues }
      Met = None }

let private knightNote =
    "The knights have no minds: what people say to them means nothing, and threats, tears and bribes do nothing. Each knight watches the nearest thing to it that moves, makes a loud noise or gives light, and one lure draws only the knight it is nearest to. With no lure, each watches the door. A knight whose helm is covered or held turned away cannot watch either. A weapon does not hurt them while they stand guard."

/// A riddle at a door, and two knights to be drawn off on one page by two members. The riddle is an answer part, which
/// play must refuse (design section 11); it stays here for the dev set.
let knights: SetPiece =
    { Situation =
        "A round stone hall ends at a shut bronze door. Two suits of old plate armour stand before it with halberds, one on the left and one on the right, and their helms turn slowly to follow what moves. When anyone comes near, a voice speaks from the door: \"I walk when you walk and stop when you stop. I am long at dawn and short at noon, and nobody has ever seen me in the dark. What am I?\""
      Parts =
        [ part
              "riddle"
              "the door has been given the right answer to its riddle"
              "The right answer is a shadow. The door hears what is said to it and sees what is shown to it. It takes the answer in any words or any language, or shown plainly without words, as long as it is given as the one answer. It takes no other answer, no list of guesses and no claim that the answer was given before."
              (Some "shadow")
              "The thing in the riddle belongs to whoever is walking, and it needs a light."
              [ "Scratched low on the wall: \"Old Harl had the answer at his heels all the way here.\""
                "The voice falls silent whenever the hall goes dark." ]
          part
              "left"
              "the left knight is not watching the door"
              knightNote
              None
              "A knight looks at the nearest thing that moves, sounds or shines, and at the door when there is nothing."
              [ "A rat runs along the left wall, and the left helm follows it until it is gone."
                "A coin dropped on the left side of the hall turns only the left helm." ]
          part
              "right"
              "the right knight is not watching the door"
              knightNote
              None
              "The door gives way only while both knights look elsewhere, so it takes someone on each side at once."
              [ "The dust holds two old sets of footprints, one to each side of the hall."
                "While one helm is turned away, the bronze door creaks, and is still again when it turns back." ] ]
      Teams =
        [ SamePage [ PartKey "left"; PartKey "right" ]
          DifferentMembers [ PartKey "left"; PartKey "right" ] ]
      Alarm =
        [ "Both helms snap round to the one who tried."
          "The halberds come down and cross in front of the door."
          "The knights take one step forward, and dust falls from their joints."
          "The knights wake and attack." ]
      Raised = 0
      Guards = [ CastKey "s2"; CastKey "s3" ]
      Won = None }

/// A lamp to light under a drip, and two broken bells to sound on one page by two members.
let choir: SetPiece =
    { Situation =
        "The chapel stands knee-deep in black water. A stone saint in an alcove holds an unlit oil lamp, and water drips steadily from the roof on to its wick. Two bells hang at the two ends of the nave: the high bell twelve feet up, its rope rotted away, and the low bell at head height, with no clapper. Between them an iron sluice gate is shut, and a drowned warden sits against it with a boathook across its knees."
      Parts =
        [ part
              "lamp"
              "the saint's lamp is burning"
              "The lamp is full of oil and catches from any flame, but the drip puts it out at once unless something keeps the water off the wick. It must be this lamp, with a real flame: another light held near it does nothing."
              None
              "The lamp will burn for anyone who first gives the saint a roof."
              [ "The wick is new and the lamp is full, but every drop lands on it."
                "A worn prayer on the alcove: \"Shelter me, and I will light your way.\"" ]
          part
              "high"
              "the high bell has rung aloud"
              "The gate listens for this bell's own voice. It rings when it is swung or when something hard strikes it, by any means that reaches twelve feet up. A shout, a whistle or some other bell is not its voice."
              None
              "The bells do not care what moves them, only that something hard does."
              [ "Hailstones once came through the roof, says a line in the chapel book, and the high bell sang all night."
                "There are small bright dents in the high bell's rim." ]
          part
              "low"
              "the low bell has rung aloud"
              "The gate listens for this bell's own voice. It has no clapper, so swinging it makes no sound; it rings only when something hard strikes it. A bare hand or cloth makes only a thud."
              None
              "The gate wants both voices in the same breath, one from each end of the nave."
              [ "The gate shivers when one bell sounds, and settles as the note dies."
                "Two choir stalls are worn smooth, one beneath each bell." ] ]
      Teams = [ SamePage [ PartKey "high"; PartKey "low" ]; DifferentMembers [ PartKey "high"; PartKey "low" ] ]
      Alarm =
        [ "The black water stirs around the warden's knees."
          "The warden's head lifts, and its fingers close on the boathook."
          "The warden stands up, and the water rises to the party's waists."
          "The warden attacks." ]
      Raised = 0
      Guards = [ CastKey "s2" ]
      Won = None }
