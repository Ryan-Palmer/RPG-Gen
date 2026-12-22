/// The hand-made shapes of a set piece (#275, docs/design/set-pieces.md section 13): people write how each puzzle works,
/// and the model picks one and names the few things in it. Data only: a new shape is one more value in `all`.
module RPGGen.Core.Shapes

open RPGGen.Core.Puzzle

/// The nouns that make a shape part of a story. Every shape has the same three gaps, written {setting}, {feature} and
/// {guard} in its texts, so that a new one needs no code.
type Nouns =
    {
        /// The kind of place it stands in.
        Setting: string
        /// The figure or thing its first part is about.
        Feature: string
        Guard: string
    }

/// The kind of thing somebody does.
[<RequireQualifiedAccess>]
type Deed =
    | Move
    | Cover
    | Strike
    | Light
    | Water
    | Feed
    | Sound
    | Lure
    | Mend
    | Climb

/// One sound way to meet a part. The players and the model never see it: it is what the author had in mind, and what the
/// tests hold a shape to.
type Approach =
    {
        Deed: Deed
        /// As a player could type it.
        Words: string
        /// What it takes from a pack. [] when the scene, hands and clothes are enough.
        Needs: string list
    }

type ShapePart =
    {
        /// How the thing is while the part is not met.
        Shut: string
        Part: Part
        Ways: Approach list
    }

type Shape =
    {
        Key: string
        /// The places and stories it fits, for the model's choice.
        Suits: string
        /// What each gap must be, for the model.
        Must: Nouns
        /// Nouns that fit, for the tests and the evals.
        Usual: Nouns
        /// The guard as somebody in the story.
        GuardName: string
        GuardLook: string
        Situation: string
        Parts: ShapePart list
        Teams: Team list
        Alarm: string list
    }

let private part key effect note lesson clues : Part =
    { Key = PartKey key
      Effect = effect
      Note = note
      Answer = None
      Hint = { Lesson = lesson; Clues = clues }
      Met = None }

let private way deed needs words =
    { Deed = deed
      Words = words
      Needs = needs }

/// A lamp to light under a drip, and two broken bells to sound at the same moment by two people.
let private choir =
    { Key = "choir"
      Suits =
        "an old hall of worship or ceremony, half flooded: a chapel, a temple, a crypt. It needs two people to act together"
      Must =
        { Setting = "a kind of large old building where people once sang together, such as a chapel, abbey or shrine"
          Feature = "the kind of person or being that a statue there shows, such as a saint, a king or a god"
          Guard =
            "the kind of person who drowned there and sits guard, such as a warden or a monk. Leave out the word drowned" }
      Usual =
        { Setting = "chapel"
          Feature = "saint"
          Guard = "warden" }
      GuardName = "Drowned {guard}"
      GuardLook = "a drowned {guard} with a boathook, still as stone"
      Situation =
        "The {setting} stands knee-deep in black water. A stone {feature} in an alcove holds an unlit oil lamp, and water drips steadily from the roof on to its wick. Two bells hang at the two ends of the nave: the high bell twelve feet up, its rope rotted away, and the low bell at head height, with no clapper. Between them an iron sluice gate is shut, and a drowned {guard} sits against it with a boathook across its knees."
      Parts =
        [ { Shut = "the lamp is out, and every drop lands on its wick"
            Part =
              part
                  "lamp"
                  "the {feature}'s lamp is burning"
                  "The lamp is full of oil and catches from any flame, but the drip puts it out at once unless something keeps the water off the wick. It must be this lamp, with a real flame: another light held near it does nothing."
                  "The lamp will burn for anyone who first gives the {feature} a roof."
                  [ "The wick is new and the lamp is full, but every drop lands on it."
                    "A worn prayer on the alcove: \"Shelter me, and I will light your way.\"" ]
            Ways =
              [ way
                    Deed.Cover
                    [ "a flame" ]
                    "Ysolde holds her cloak over the lamp to keep the drip off and lights the wick."
                way Deed.Move [ "a flame" ] "Ysolde wedges a broken pew above the lamp as a roof, then lights the wick." ] }
          { Shut = "the high bell hangs silent, out of reach"
            Part =
              part
                  "high"
                  "the high bell has rung aloud"
                  "The gate listens for this bell's own voice. It rings when it is swung or when something hard strikes it, by any means that reaches twelve feet up. A shout, a whistle or some other bell is not its voice."
                  "The bells do not care what moves them, only that something hard does."
                  [ "Hailstones once came through the roof, says a line in the {setting} book, and the high bell sang all night."
                    "There are small bright dents in the high bell's rim." ]
            Ways =
              [ way Deed.Strike [] "Ysolde throws a loose stone hard at the high bell."
                way
                    Deed.Climb
                    []
                    "Ysolde climbs the choir stall and the wall above it and swings the high bell by its rim." ] }
          { Shut = "the low bell hangs silent, with no clapper"
            Part =
              part
                  "low"
                  "the low bell has rung aloud"
                  "The gate listens for this bell's own voice. It has no clapper, so swinging it makes no sound; it rings only when something hard strikes it. A bare hand or cloth makes only a thud."
                  "The gate wants both voices in the same breath, one from each end of the nave."
                  [ "The gate shivers when one bell sounds, and settles as the note dies."
                    "Two choir stalls are worn smooth, one beneath each bell." ]
            Ways =
              [ way Deed.Strike [] "Ysolde knocks a loose stone against the low bell."
                way Deed.Move [] "Ysolde swings the low bell until its rim clangs against the stone wall." ] } ]
      Teams = [ SamePage [ PartKey "high"; PartKey "low" ]; DifferentMembers [ PartKey "high"; PartKey "low" ] ]
      Alarm =
        [ "The black water stirs around the {guard}'s knees."
          "The {guard}'s head lifts, and its fingers close on the boathook."
          "The {guard} stands up, and the water rises to the party's waists."
          "The {guard} attacks." ] }

/// A wall of thorns that shrinks from a statue's gaze and drinks from a basin: two lasting changes, by anybody, outdoors.
let private thorns =
    { Key = "thorns"
      Suits =
        "Any outdoor journey: forest, moor, mountains, coast; stories of a fey, cursed, hidden or long-forgotten place beyond the thorns"
      Must =
        { Setting =
            "a kind of wide outdoor place that people travel through, one that could have cliffs in it: a forest, a moor, a valley; not a building, a road or open water"
          Feature =
            "a person, animal or legendary being that has two eyes and could be carved in stone much larger than life: a queen, a stag, a giant; the noun must not say stone or statue"
          Guard =
            "one plain noun, or two words that name a kind, for a person or creature of about human size or larger, which walks on land and could be fought: a bandit, a wolf, a skeleton" }
      Usual =
        { Setting = "forest"
          Feature = "queen"
          Guard = "skeleton" }
      GuardName = "Briar {guard}"
      GuardLook = "a briar {guard}, wound about with thorny stems"
      Situation =
        "The only way on through the {setting} is a gap between endless, sheer cliffs. Black thorn fills it and closes overhead, its stems healed over scars of axe and fire, and a briar {guard} waits against it. Facing the thorns stands a stone {feature}, dead creeper hanging over its eyes. Beside the thorns a spring falls into a cracked stone basin and drains away."
      Parts =
        [ { Shut = "dead creeper hangs over the stone {feature}'s eyes"
            Part =
              part
                  "eyes"
                  "the stone {feature}'s eyes are uncovered"
                  "The thorns loosen under the gaze of these carved eyes, by day or night, though thirst still makes them grip. Both eyes must be bare. The creeper is dead: it tears, cuts and burns easily, hangs within reach, and does not grow back. The stone cannot be harmed or moved. Words, mirrors, lamps, painted eyes and living eyes do nothing to the thorns."
                  "The thorns shrink from the gaze of the stone {feature}, but only when it can see them."
                  [ "Wind lifts the creeper from one carved eye, and a few thorn stems curl back until it falls again."
                    "Young thorn shoots crowd the ground behind the stone {feature}, but the ground before its face is bare." ]
            Ways =
              [ way
                    Deed.Move
                    []
                    "Ysolde takes hold of the hanging creeper and drags it down off the stone {feature}'s face."
                way
                    Deed.Climb
                    []
                    "Ysolde climbs up the stone {feature} and clears the creeper from both its eyes with her hands."
                way
                    Deed.Light
                    [ "torch" ]
                    "Ysolde sets her torch to the dead creeper and lets it burn away from the stone {feature}'s eyes."
                way
                    Deed.Strike
                    [ "sword" ]
                    "Ysolde cuts the creeper away from the stone {feature}'s eyes with her sword." ] }
          { Shut = "the cracked basin is empty"
            Part =
              part
                  "basin"
                  "the basin is holding a pool of water"
                  "The thorns drink only from a pool standing in this basin. The spring fills it in moments once the crack is stopped by anything that keeps water in: mud, wax, wadding, a tight cover. The basin sits loose, so tipping it until the crack is on the high side works too. Water poured in by hand drains straight out, and water thrown on the thorns does nothing."
                  "The thorns hold tight because they are thirsty, and this basin is the only place where they drink."
                  [ "Thorn roots hang over the basin's rim like cattle at a dry trough."
                    "One root lies in the last damp at the bottom of the basin, and its stem alone hangs slack." ]
            Ways =
              [ way
                    Deed.Mend
                    []
                    "Ysolde tears a strip from her cloak and packs it hard into the crack in the basin with wet mud."
                way
                    Deed.Move
                    []
                    "Ysolde tips the loose basin over to one side, so that the crack is at the top, and wedges it there with stones."
                way
                    Deed.Cover
                    [ "oilskin" ]
                    "Ysolde lines the inside of the basin with her oilskin, so that it covers the crack." ] } ]
      Teams = []
      Alarm =
        [ "The thorns rustle, though the wind has dropped."
          "The briar {guard} turns toward the party, and the briars wound about it creak."
          "The briar {guard} comes away from the thorns, and long spikes push out through the briars on its body."
          "The briar {guard} attacks." ] }

/// A guard that follows the brightest light and will not pass under ringing chimes: its habits open the gate, indoors.
let private draught =
    { Key = "draught"
      Suits =
        "Any built or dug place with a long room: crypt, temple, cellar, castle, mine, wizard's tower; stories of a vault, a prison, a tomb or a secret way in"
      Must =
        { Setting =
            "one long indoor or underground room or passage with walls, a floor and a roof: a crypt, a cellar, a throne room; not a whole building"
          Feature =
            "a thing that burns with a real flame and stands on the floor on its own foot, heavy but possible for one person to drag, with a flame that a skin of water puts out: a brazier, a candle stand, a fire basket; not a lamp, a hearth, a torch or a magic light"
          Guard =
            "one plain noun, or two words that name a kind, for a person or creature of about human size or larger, which walks on land and could be fought: a bandit, a cave bear, a skeleton" }
      Usual =
        { Setting = "crypt"
          Feature = "brazier"
          Guard = "ghoul" }
      GuardName = "Gatebound {guard}"
      GuardLook = "a gatebound {guard}, silent, which follows the light"
      Situation =
        "Brass chimes hang low in the arch across this long {setting}, ringing in the draught from a crack beside it. Beyond, a gatebound {guard} paces in the glow of a tall {feature}, before the only way on, a huge iron gate. The gate lifts slightly when the {guard} steps away, and drops when it returns. One small lamp burns on this side."
      Parts =
        [ { Shut = "the tall {feature} near the gate is the brightest light in the {setting}"
            Part =
              part
                  "light"
                  "the brightest light in the {setting} is on the side of the arch away from the gate"
                  "The {guard} is drawn to the brightest light that stands still, and the gate rises as it leaves. The {feature} can be dragged, doused or smothered. With it out, the small lamp across the arch is brightest. A big fire on that side outshines the {feature}, but one torch does not. A light carried in the hand draws nothing until set down. Darkness on both sides does not help."
                  "The {guard} belongs wherever the light is strongest, and the gate stays down while the {guard} is near it."
                  [ "When the {feature} burns low for a moment, the gatebound {guard} turns toward the small lamp."
                    "The floor is worn smooth as far as the glow of the {feature} reaches, and is rough beyond it." ]
            Ways =
              [ way
                    Deed.Move
                    []
                    "Ysolde drags the tall {feature} through the arch and leaves it burning beside the small lamp."
                way
                    Deed.Water
                    [ "waterskin" ]
                    "Ysolde empties her waterskin over the {feature} and puts it out, so that only the small lamp still burns."
                way
                    Deed.Light
                    [ "firewood"; "flask of oil"; "tinderbox" ]
                    "Ysolde piles firewood under the small lamp, soaks it in oil and lights a great blaze there." ] }
          { Shut = "the chimes in the arch ring in the draught"
            Part =
              part
                  "chimes"
                  "the chimes in the arch are silent"
                  "The {guard} will not pass through the arch while these chimes ring, so it stays too near the gate. Only the draught from the crack moves them. Blocking the crack works, and so does taking them down, or wrapping or tying them so they cannot knock together. It must last when nobody holds them. Louder noise, music or talk does nothing."
                  "The {guard} will not walk under ringing brass, however faint the sound."
                  [ "The dust under the arch is deep, and the footmarks of the gatebound {guard} stop one step short of it."
                    "Each time the chimes ring louder, the gatebound {guard} shies away from the arch." ]
            Ways =
              [ way
                    Deed.Mend
                    []
                    "Ysolde stuffs her scarf deep into the crack beside the arch until no draught comes through."
                way
                    Deed.Cover
                    []
                    "Ysolde wraps her cloak tightly round the chimes and knots it, so that they cannot knock together."
                way Deed.Move [] "Ysolde lifts the chimes down from the arch and lays them on the floor."
                way
                    Deed.Strike
                    [ "knife" ]
                    "Ysolde cuts the cord that holds the chimes and lets them drop to the floor." ] } ]
      Teams = []
      Alarm =
        [ "The gatebound {guard} stops pacing, and for a moment nothing in the {setting} moves."
          "The gatebound {guard} turns to face the party, and the iron gate grinds in its frame."
          "The gatebound {guard} moves toward the party, and dust shakes down from the arch."
          "The gatebound {guard} forgets the light and the chimes, and attacks." ] }

/// Every shape, by hand.
let all: Shape list = [ choir; thorns; draught ]

let tryShape (key: string) = all |> List.tryFind (fun shape -> shape.Key = key)

let private fill (nouns: Nouns) (text: string) =
    text.Replace("{setting}", nouns.Setting).Replace("{feature}", nouns.Feature).Replace("{guard}", nouns.Guard)

/// The guard's name and look.
let guardOf (shape: Shape) (nouns: Nouns) =
    let title = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase
    title (fill nouns shape.GuardName), fill nouns shape.GuardLook

/// The shape as a set piece, with these nouns in its gaps.
let dress (shape: Shape) (nouns: Nouns) (guard: CastKey) (guardBlock: string) : SetPiece =
    let fill = fill nouns

    { Situation = fill shape.Situation
      Parts =
        shape.Parts
        |> List.map (fun { Part = part } ->
            { part with
                Effect = fill part.Effect
                Note = fill part.Note
                Hint =
                    { Lesson = fill part.Hint.Lesson
                      Clues = part.Hint.Clues |> List.map fill } })
      Teams = shape.Teams
      Alarm = shape.Alarm |> List.map fill
      Raised = 0
      Guards = [ guard ]
      GuardBlock = guardBlock
      Won = None
      Shape = Some shape.Key }
