/// The hand-made shapes of a set piece (#275, docs/design/set-pieces.md section 13): people write how each puzzle works,
/// and the model picks one and names the few things in it. Data only: a new shape is one more value in `all`.
module RPGGen.Core.Shapes

open RPGGen.Core.Puzzle

/// The nouns that make a shape part of a story. Every shape has the same three gaps, written {setting}, {feature} and
/// {guard} (with {it} and {its}, the guard's pronouns) in its texts, so that a new one needs no code.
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

/// What a guard is, which decides its stat block (`SetPieces.blockFor`).
[<RequireQualifiedAccess>]
type GuardKind =
    | Living
    | Dead
    | Beast

/// She, he or it: the texts' verbs have no form for "they".
type Guard =
    { Noun: string
      Kind: GuardKind
      Pronouns: Pronouns }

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
        /// What the place must be: for the question whether it suits a place, and for the noun.
        MustSetting: string
        MustFeature: string
        /// The guards it may have: the model picks one.
        Guards: Guard list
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

let private guard kind pronouns noun =
    { Noun = noun
      Kind = kind
      Pronouns = pronouns }

let private way deed needs words =
    { Deed = deed
      Words = words
      Needs = needs }

/// A lamp to light under a drip, then a bell to ring and a wheel to hold at the same moment, by two people.
let private chapel =
    { Key = "chapel"
      Suits =
        "Any old built place with a high roof that water has got into: a chapel, temple, tomb, guildhall or castle hall; stories of floods, drowned towns, rivers and the sea.. It needs two people to act together"
      MustSetting =
        "one large, long room or hall, with a roof well over twelve feet high and only one storey: a chapel, a temple, a great hall; not a cave, a cellar, a ship or a building of many rooms"
      MustFeature =
        "a person or person-like being with hands and a head, which could be carved in stone holding a lamp: a saint, a king, an angel; the noun must not say stone or statue"
      Guards =
        [ guard GuardKind.Dead Pronouns.She "warden"
          guard GuardKind.Dead Pronouns.He "watchman"
          guard GuardKind.Dead Pronouns.He "boatman"
          guard GuardKind.Dead Pronouns.She "servant"
          guard GuardKind.Dead Pronouns.He "guardsman" ]
      Usual =
        { Setting = "chapel"
          Feature = "saint"
          Guard = "warden" }
      GuardName = "Drowned {guard}"
      GuardLook = "a drowned {guard} with a boathook, still as stone"
      Situation =
        "The {setting} stands knee-deep in black water. A stone {feature} holds an unlit oil lamp toward an iron sluice gate, the only way on, and the roof drips on to its wick. Black weed binds the gate, thinnest where the lamp faces it. Snapped poles float under an iron wheel beside the gate. At the far end the high bell hangs twelve feet up, ropeless. A drowned {guard} sits against the gate with a boathook."
      Parts =
        [ { Shut = "the {feature}'s lamp is unlit, and water drips on to its wick"
            Part =
              part
                  "lamp"
                  "the {feature}'s lamp is burning"
                  "The lamp is full of oil and catches from any flame, but the drip puts it out at once unless something keeps the water off the wick. It must be this lamp, with a real flame: another light held near it does nothing. The weed lets go of the gate only in this lamp's light, and grows back at once if it is cut or torn."
                  "The weed cannot bear the light of this lamp, and the lamp cannot bear the drip."
                  [ "The wick is new and the lamp is full, but every drop lands on it."
                    "Old soot marks the wall above the lamp, and the weed is thin and grey on the bars that face it." ]
            Ways =
              [ way
                    Deed.Cover
                    [ "tinderbox" ]
                    "Ysolde hangs her cloak over the stone {feature}'s head and arm like a tent, and lights the dry wick beneath it."
                way
                    Deed.Move
                    [ "shield"; "torch" ]
                    "Ysolde wedges a shield above the lamp so that the drip runs off to one side, then lights the wick with her torch."
                way
                    Deed.Mend
                    [ "pitch"; "tinderbox" ]
                    "Ysolde climbs up and plugs the leak in the roof with pitch, then lights the lamp." ] }
          { Shut = "the high bell hangs silent, with no rope"
            Part =
              part
                  "high"
                  "the high bell has rung aloud"
                  "The gate listens for this bell's own voice, and it is loose only while the bell sounds. The bell rings when it is swung or when something hard strikes it, by any means that reaches twelve feet up. The wall below it is rough enough to climb. A shout, a whistle or some other bell is not its voice."
                  "The bell sounds for anything that swings it or strikes it hard, and the gate is loose only until the note dies."
                  [ "A gust makes the high bell hum, and the gate rattles loose in its frame until the hum dies."
                    "There are small bright dents in the high bell's rim." ]
            Ways =
              [ way
                    Deed.Climb
                    []
                    "Ysolde climbs the rough wall to the high bell and swings it with her free hand until it rings."
                way
                    Deed.Move
                    [ "rope" ]
                    "Ysolde throws a rope over the arm of the high bell and pulls on it to set the bell swinging."
                way Deed.Strike [] "Ysolde picks a loose stone out of the water and throws it hard at the high bell." ] }
          { Shut = "the iron wheel stands at rest"
            Part =
              part
                  "wheel"
                  "the iron wheel has been held turned"
                  "The wheel lifts the gate, but only while the bell sounds. Strong arms, a lever, a rope or a person's whole weight will turn it. It springs back when let go. A jam, a knot or a hung weight counts as holding it at that moment, but the wheel throws out whatever is left in it within a few breaths, so it never stays turned for later."
                  "The wheel gives way to weight as well as strength, but it soon throws off whatever is left in it, and it lifts the gate only while the bell sounds."
                  [ "The wheel shakes, spits a splinter of old pole from between its spokes, and springs back to rest."
                    "Frayed ends of rope hang from the spokes, and the rim is worn bright where hands once held it." ]
            Ways =
              [ way Deed.Move [] "Ysolde takes the iron wheel in both hands, heaves it round and holds it there."
                way
                    Deed.Climb
                    []
                    "Ysolde climbs on to the spokes of the wheel and hangs there with her whole weight, so that it stays turned."
                way
                    Deed.Move
                    [ "crowbar" ]
                    "Ysolde pushes a crowbar through the spokes and leans on the end of it to hold the wheel round."
                way
                    Deed.Move
                    [ "rope" ]
                    "Ysolde ties a rope to the rim of the wheel and leans back on it to keep the wheel turned." ] } ]
      Teams =
        [ SamePage [ PartKey "high"; PartKey "wheel" ]
          DifferentMembers [ PartKey "high"; PartKey "wheel" ] ]
      Alarm =
        [ "The black water stirs around the drowned {guard}'s knees."
          "The drowned {guard} lifts {its} head, and {its} fingers close on the boathook."
          "The drowned {guard} stands up, and the water rises to the party's waists."
          "The drowned {guard} attacks." ] }

/// A wall of thorns that shrinks from a statue's gaze and drinks from a basin: two lasting changes, by anybody, outdoors.
let private thorns =
    { Key = "thorns"
      Suits =
        "Any outdoor journey: forest, moor, mountains, coast; stories of a fey, cursed, hidden or long-forgotten place beyond the thorns"
      MustSetting =
        "a wide outdoor place that people travel through, one that could have cliffs in it: a forest, a moor, a valley; not a building, a road or open water"
      MustFeature =
        "a person, animal or legendary being that has two eyes and could be carved in stone much larger than life: a queen, a stag, a giant; the noun must not say stone or statue"
      Guards =
        [ guard GuardKind.Living Pronouns.She "hunter"
          guard GuardKind.Living Pronouns.He "traveller"
          guard GuardKind.Dead Pronouns.It "skeleton"
          guard GuardKind.Dead Pronouns.She "dead traveller"
          guard GuardKind.Beast Pronouns.It "wolf" ]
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
          "The briar {guard} comes away from the thorns, and long spikes push out through the briars on {its} body."
          "The briar {guard} attacks." ] }

/// A guard that follows the brightest light and will not pass under ringing chimes: its habits open the gate, indoors.
let private draught =
    { Key = "draught"
      Suits =
        "Any built or dug place with a long room: crypt, temple, cellar, castle, mine, wizard's tower; stories of a vault, a prison, a tomb or a secret way in"
      MustSetting =
        "one long indoor or underground room or passage with walls, a floor and a roof: a crypt, a cellar, a throne room; not a whole building"
      MustFeature =
        "a thing that burns with a real flame and stands on the floor on its own foot, heavy but possible for one person to drag, with a flame that a skin of water puts out: a brazier, a candle stand, a fire basket; not a lamp, a hearth, a torch or a magic light"
      Guards =
        [ guard GuardKind.Living Pronouns.She "warden"
          guard GuardKind.Living Pronouns.He "watchman"
          guard GuardKind.Dead Pronouns.It "skeleton"
          guard GuardKind.Dead Pronouns.It "ghoul"
          guard GuardKind.Beast Pronouns.It "hound" ]
      Usual =
        { Setting = "crypt"
          Feature = "brazier"
          Guard = "ghoul" }
      GuardName = "Gatebound {guard}"
      GuardLook = "a gatebound {guard}, silent, which follows the light"
      Situation =
        "Brass chimes hang low in the arch across this long {setting}, ringing in the draught from a crack beside it. Beyond, only a few paces short of a huge iron gate, the only way on, a gatebound {guard} walks in the glow of a tall {feature}. The gate lifts slightly when the {guard} steps away, and drops when {it} returns. One small lamp burns on this side."
      Parts =
        [ { Shut = "the tall {feature} near the gate is the brightest light in the {setting}"
            Part =
              part
                  "light"
                  "the brightest light in the {setting} is on the side of the arch away from the gate"
                  "The {guard} is drawn to the brightest light that stands still, and the gate rises as {it} leaves. The {feature} can be dragged, doused or smothered. With it out, the small lamp across the arch is brightest. A big fire on that side outshines the {feature}, but one torch does not. A light carried in the hand draws nothing until set down. Darkness on both sides does not help."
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
                  "The {guard} will not pass through the arch while these chimes ring, so {it} stays too near the gate. Only the draught from the crack moves them. Blocking the crack works, and so does taking them down, or wrapping or tying them so they cannot knock together. It must last when nobody holds them. Louder noise, music or talk does nothing."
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

/// A frozen pulley to thaw and a dish to weigh down, by anybody: a door off a street or market.
let private market =
    { Key = "market"
      Suits =
        "any built-up place in the open air in a town or village: a street, market, alley, square or yard; stories of a hidden yard, a back way, a secret house or a thief's trail. Not a room, a cellar, open country or a waterside"
      MustSetting =
        "an open-air place between buildings in a town: a market, an alley, a square; not a building, a room, a whole town or a waterside"
      MustFeature =
        "a person or person-like being with two hands, which could be carved in stone holding something up: a merchant, a saint, a giant; the noun must not say stone or statue"
      Guards =
        [ guard GuardKind.Living Pronouns.She "porter"
          guard GuardKind.Living Pronouns.He "watchman"
          guard GuardKind.Dead Pronouns.It "skeleton"
          guard GuardKind.Dead Pronouns.He "dead watchman"
          guard GuardKind.Beast Pronouns.It "mastiff" ]
      Usual =
        { Setting = "market"
          Feature = "merchant"
          Guard = "porter" }
      GuardName = "Frostbound {guard}"
      GuardLook = "a frostbound {guard}, white with rime, with an iron key frozen to {its} neck"
      Situation =
        "The way on from the {setting} is a low iron door in a deep stone arch. Townsfolk keep clear, for a frostbound {guard} waits against it, the door's key frozen so deep in {its} neck that only {its} fall would free it. Beside the arch a stone {feature} holds up a small pulley, locked in the same blue frost. A chain runs over the pulley, from a wide, empty iron dish to the bolt inside the door. Loose stones lie along the wall."
      Parts =
        [ { Shut = "blue frost locks the pulley in the stone {feature}'s hands"
            Part =
              part
                  "pulley"
                  "the pulley is free of frost"
                  "The frost is old magic, and it stops the chain from running. Warmth melts it: a flame, hot water, breath, or warm hands or cloth held there for a while. Salt melts it too. Once melted, it does not come back. The pulley is within easy reach. Frost that is only scraped, chipped or knocked off grows back at once, and cold water freezes on to it."
                  "The blue frost grows back over every scrape, but not where something warm has touched it."
                  [ "A warm breath drifts over the pulley, and a wet patch opens in the frost and stays open."
                    "Somebody has scraped at the pulley with a blade, and thick new frost fills every scratch." ]
            Ways =
              [ way
                    Deed.Move
                    []
                    "Ysolde cups both bare hands round the pulley and breathes on it until the frost melts away."
                way
                    Deed.Cover
                    []
                    "Ysolde takes off her cloak, still warm from her back, and holds it wrapped round the pulley until the frost melts."
                way
                    Deed.Light
                    [ "torch" ]
                    "Ysolde holds her burning torch under the pulley until all the frost has run off as water."
                way
                    Deed.Water
                    [ "waterskin"; "cooking pot"; "firewood"; "tinderbox" ]
                    "Ysolde heats water in her cooking pot over a small fire and pours it over the frozen pulley." ] }
          { Shut = "the iron dish hangs empty on its chain"
            Part =
              part
                  "dish"
                  "the iron dish is weighed down by a heavy load"
                  "A heavy dish pulls the chain, and the chain draws the bolt once the pulley can turn. Any load as heavy as a bucket of stones will do, in the dish or tied to it, and a person sitting in it counts. A push or pull by hand does not count, for the dish swings up again when let go. Coins and gifts count only for their weight."
                  "The chain answers to weight in the dish, and only for as long as the weight stays there."
                  [ "A pigeon lands in the iron dish, and the chain creaks tight until the bird flies off."
                    "The inside of the dish is dented and scored, and stone dust lies in the scratches." ]
            Ways =
              [ way
                    Deed.Move
                    []
                    "Ysolde gathers the loose stones from along the wall and piles them into the iron dish until it is full."
                way Deed.Climb [] "Ysolde climbs into the iron dish and sits there with her whole weight."
                way
                    Deed.Move
                    [ "rope" ]
                    "Ysolde ties the biggest of the loose stones under the iron dish with her rope and leaves it hanging there." ] } ]
      Teams = []
      Alarm =
        [ "Frost crackles across the iron door."
          "The frostbound {guard} turns {its} head toward the party, and ice cracks at {its} neck."
          "The frostbound {guard} comes away from the door, and leaves white footprints on the ground."
          "The frostbound {guard} attacks." ] }

/// A sleeping figurehead to wake and an eel to get off the rudder, by anybody: a barge at a quay or pier.
let private quay =
    { Key = "quay"
      Suits =
        "any open-air place where a boat can tie up, of wood or stone: a quay, pier, wharf, landing, jetty or canal side; stories of smugglers, ferries, islands, rivers and the sea. Not a ship at sea, a cave, a building, or a street away from the water"
      MustSetting =
        "an open-air place where a boat can tie up: a wharf, a pier, a landing; not a boat, a building, a street or the water itself"
      MustFeature =
        "a person, animal or legendary being with a face and two eyes, which could be carved in wood at the front of a boat: a mermaid, a swan, a dragon; the noun must not say wooden or figurehead"
      Guards =
        [ guard GuardKind.Living Pronouns.He "ferryman"
          guard GuardKind.Living Pronouns.He "boatman"
          guard GuardKind.Dead Pronouns.It "skeleton"
          guard GuardKind.Dead Pronouns.He "dead ferryman"
          guard GuardKind.Beast Pronouns.It "mastiff" ]
      Usual =
        { Setting = "wharf"
          Feature = "mermaid"
          Guard = "ferryman" }
      GuardName = "Chainbound {guard}"
      GuardLook = "a chainbound {guard}, with a heavy old chain wound round {its} chest"
      Situation =
        "The way on from the {setting} is a small black barge, the only boat that knows the route. Local people leave it alone, for no pole or rope will move it. The carved wooden {feature} at its prow is snoring, with its eyes shut. At the stern, within arm's reach, a long grey eel is coiled tight round the rudder. A chainbound {guard} waits against the barge, and the sleep and the eel came when {it} did."
      Parts =
        [ { Shut = "the carved wooden {feature} at the prow is asleep"
            Part =
              part
                  "sleeper"
                  "the carved wooden {feature} is wide awake"
                  "The barge moves only when this carving is awake. A loud noise close to it, cold water in its face, or a hard knock or shake wakes it. Once awake, it stays awake. What is said does not matter, only how loud it is. Quiet words, soft music, or lifting its eyelids by hand only make it grumble and snore again."
                  "The barge sleeps while the wooden {feature} sleeps, and it is only a sleeper: what would wake a person wakes it."
                  [ "A gull screams beside the wooden {feature}, and one carved eye opens, then shuts again in the quiet."
                    "A few cold drops splash the wooden face. The snoring stops for a moment, and the whole barge rocks." ]
            Ways =
              [ way
                    Deed.Sound
                    []
                    "Ysolde leans close to the wooden {feature}'s head, claps her hands and shouts as loudly as she can."
                way
                    Deed.Water
                    []
                    "Ysolde scoops up cold water in both hands and throws it in the wooden {feature}'s face, again and again, until it wakes."
                way Deed.Sound [ "horn" ] "Ysolde blows a long blast on her horn right beside the wooden {feature}."
                way
                    Deed.Strike
                    []
                    "Ysolde raps hard on the wooden {feature}'s brow with her knuckles until its eyes open." ] }
          { Shut = "a long grey eel is coiled tight round the barge's rudder"
            Part =
              part
                  "eel"
                  "the rudder is free of the eel"
                  "The barge will not set off while the eel holds its rudder. Food, or anything that wriggles like food, draws the eel off. A bright light held close drives it off, and killing it works too. Once off, it swims away for good. Bare hands slide off its slime, and pulling only makes it grip tighter. It takes no notice of noise."
                  "The eel is hungry and hates bright light, and it grips harder when it is pulled."
                  [ "A small fish wriggles past the rudder. The eel stretches after it, and its coils go slack until the fish is gone."
                    "A gleam of light falls on the eel, and it lets one coil slip as it hides its head." ]
            Ways =
              [ way
                    Deed.Lure
                    []
                    "Ysolde trails her bootlace in the water and wriggles it like a worm, and leads the eel away from the rudder."
                way
                    Deed.Feed
                    [ "dried meat" ]
                    "Ysolde drops strips of dried meat into the water, each one further from the rudder, so that the eel lets go to eat them."
                way
                    Deed.Light
                    [ "torch" ]
                    "Ysolde holds her burning torch low over the rudder, close to the eel's head, until it lets go and flees." ] } ]
      Teams = []
      Alarm =
        [ "A chain clinks, though nothing has touched it."
          "The chainbound {guard} lifts {its} head, and the chain tightens round {its} chest."
          "The chainbound {guard} comes away from the barge toward the party, and the chain drags along behind it."
          "The chainbound {guard} attacks." ] }

/// Every shape, by hand.
let all: Shape list = [ chapel; thorns; draught; market; quay ]

let tryShape (key: string) = all |> List.tryFind (fun shape -> shape.Key = key)

let private gendered (pronouns: Pronouns) (text: string) =
    text.Replace("{it}", Pronouns.subject pronouns).Replace("{its}", Pronouns.possessive pronouns)

let private fill (shape: Shape) (nouns: Nouns) (text: string) =
    let pronouns =
        shape.Guards
        |> List.tryFind (fun guard -> guard.Noun = nouns.Guard)
        |> Option.map _.Pronouns
        |> Option.defaultValue Pronouns.It

    text.Replace("{setting}", nouns.Setting).Replace("{feature}", nouns.Feature).Replace("{guard}", nouns.Guard)
    |> gendered pronouns

/// The guard's name and look.
let guardOf (shape: Shape) (nouns: Nouns) =
    let title = System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase
    title (fill shape nouns shape.GuardName), fill shape nouns shape.GuardLook

/// What the party sees, with its three gaps open, for the model to name them. No guard is chosen yet, so it is "it".
let gaps (shape: Shape) = gendered Pronouns.It shape.Situation

/// What the party sees of it, at a place not named.
let scene (shape: Shape) = fill shape { shape.Usual with Setting = "place" } (gaps shape)

/// The shape as a set piece, with these nouns in its gaps.
let dress (shape: Shape) (nouns: Nouns) (guard: CastKey) (guardBlock: string) : SetPiece =
    let fill = fill shape nouns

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
