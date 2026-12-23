/// The two hand-written set pieces of the #254 spike (docs/design/set-pieces.md), used by the frozen action sets and
/// the Core tests (which compile this file too, so it reads only Core). Frozen with the sets: change only in their own
/// commit.
module RPGGen.Eval.SetPieceFixtures

open RPGGen.Core
open RPGGen.Core.Puzzle

let private part key effect note answer lesson clues : Part =
    { Key = PartKey key
      Effect = effect
      Note = note
      Answer = answer
      Hint = { Lesson = lesson; Clues = clues }
      Met = None }

let private knightNote =
    "The knights have no minds: what people say to them means nothing, and threats, tears and bribes do nothing. Each knight watches the nearest thing to it that moves, makes a loud noise or gives light, and one lure draws only the knight it is nearest to. With no lure, each watches the door. A knight whose helm is covered or held turned away cannot watch either. A weapon does not hurt them while they stand guard."

/// A riddle at a door, and two knights to be drawn off on one page by two members. Never played: the riddle is an answer
/// part (SetPieces.answerParts). Kept as it was for the dev set.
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
      GuardBlock = "guard"
      Won = None
      Shape = None }

/// A lamp to light under a drip, and two broken bells to sound on one page by two members. No longer a shape of the
/// library (its bells were nearly one task; `chapel` took its place): kept for the spent blind set and the rules' tests.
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
      GuardBlock = "skeleton"
      Won = None
      Shape = Some "choir" }

// ---------- The worlds ----------

let private entry key kind name entity : CastEntry =
    { Key = CastKey key
      Kind = kind
      Name = name
      Pronouns = None
      Role = "part of the set piece"
      Wants = None
      Bound = Some(entity, 0)
      Safe = false
      Hub = None }

/// The events that bring the party of `world` to a set piece: its place joined to where they were, its guards there
/// (calm), and an arc of one act whose only waiting beat is the set piece.
let private events
    (placeName: string)
    (guards: (string * string * Pronouns) list)
    (piece: SetPiece)
    (world: World)
    : Event list =
    let context: Decide.Context =
        { Rng = Rng.seeded 7UL
          AttackedThisPage = Set.empty
          Denials = None
          MayStopFighting = Set.empty
          RoundPage = false
          Budget = Decide.Budget.Unchecked }

    let place =
        CreateLocation
            { Name = placeName
              Description = piece.Situation
              Visual = placeName
              ConnectTo = Some(Place "here")
              WayThere = "through the arch"
              WayBack = "back through the arch"
              PartyEntersNow = true }

    let guard (name, concept, pronouns) =
        CreateCharacter
            { Name = name
              Pronouns = Some pronouns
              Concept = concept
              Visual = concept
              Description = concept
              StatBlock = Some piece.GuardBlock
              Attitude = Indifferent
              Place = Place "here"
              Carrying = [] }

    let built, made =
        match Decide.applyOps context world (place :: List.map guard guards) with
        | built, made, [] -> built, made
        | _, _, rejected -> failwithf "set piece fixture: %A" rejected

    let idOf name = (built.Characters.Values |> Seq.find (fun who -> who.Name = name)).Id

    let cast =
        entry "s1" CastPlace placeName (Location built.PartyLocation)
        :: (guards
            |> List.mapi (fun index (name, _, _) -> entry $"s{index + 2}" CastPerson name (Character(idOf name))))

    let arc =
        { Throughline = "The way on is shut."
          Ending = "Will the party get through?"
          Opening =
            { Place = CastKey "s1"
              Situation = piece.Situation
              Present = [] }
          Acts =
            [ { Number = 1
                Question = "What is behind it?"
                Front =
                  { Name = "nothing stirs"
                    Owner = None
                    Wants = "nothing"
                    Steps = []
                    Pace = ClockPace.Slow
                    TimeBound = false }
                Began = Some 0
                Ended = None
                Detailed = true } ]
          Beats =
            [ { Key = BeatKey "a1"
                Act = 1
                What = "The way opens."
                Lead = "There is a way through."
                Turn = false
                Needs = [ CastKey "s1" ]
                Routes = []
                Opened = None
                Pushed = None
                Reached = None
                Lost = None
                SetPiece = Some piece } ]
          Cast = cast
          Closed = None }

    made @ [ ArcDrafted arc ]

/// The knights' hall, for any party.
let private knightsEvents =
    events
        "Hall of the Still Knights"
        [ "Left Knight", "a suit of old plate armour that turns its helm to watch", Pronouns.It
          "Right Knight", "a suit of old plate armour that turns its helm to watch", Pronouns.It ]
        knights

let atKnights (world: World) = Evolve.fold world (knightsEvents world)

/// The drowned chapel, for any party.
let choirEvents =
    events
        "The Drowned Choir"
        [ "Drowned Warden", "a drowned warden with a boathook, still as stone", Pronouns.She ]
        choir

let atChoir (world: World) = Evolve.fold world (choirEvents world)

/// A shape of the library with its usual nouns, for any party.
let shapeEvents (shape: Shapes.Shape) =
    let piece = Shapes.dress shape shape.Usual (CastKey "s2") "skeleton"
    let name, look = Shapes.guardOf shape shape.Usual
    let guard = shape.Guards |> List.find (fun guard -> guard.Noun = shape.Usual.Guard)
    events $"The {shape.Usual.Setting}" [ name, look, guard.Pronouns ] piece

/// What the `choir` cassette's lines use beside the party's own things (#275).
let choirGear: Op list =
    [ "Torch"; "Tinderbox" ]
    |> List.map (fun name ->
        CreateItem
            { Name = name
              Description = ""
              Category = ItemCategory.Gear
              SrdKey = None
              ValueCp = None
              Destination = Destination "ysolde"
              Quantity = 1 })

/// The `choir` cassette's story: a wrong try, then the lamp, then both bells.
let choirScript =
    [ "Ysolde lights her torch and holds it up beside the saint's lamp."
      "Ysolde holds her shield over the saint's lamp to keep the drip off and lights the wick with her torch."
      "Ysolde strikes the low bell with her mace while Fenn throws his dagger hard at the high bell." ]
