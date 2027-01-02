/// Pictures for a story: a full-length portrait per character and look (made once per look, kept for the sheet and as a reference; Portraits) and
/// one image per page with up to four portrait references. Defaults decided in Phase 0 (docs/phase0-findings.md,
/// "Image bake-off 2" and "FLUX.3 action-staging rerun"): FLUX.3 klein int8, 16 steps;
/// page references are the top half of each portrait, plus a staging line and each character's `visual` text.
module RPGGen.Engine.Illustrate

open System
open System.Buffers.Binary
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
open System.Threading
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine.Comfy

// ---------- Fixed choices ----------

let unetModel = "flux3-image-klein-int8-convrot.safetensors"
let textEncoderModel = "qwen3vl_4b_int8_convrot.safetensors"
let vaeModel = "flux2-vae.safetensors"
let steps = 16

/// Each reference is scaled to this size inside ReferenceMultiLatent (the staging rerun's setting).
let referenceMegapixels = 0.5

/// Kept from the top of a portrait for a page reference: full-length references pulled every figure into the
/// portrait pose; the top half does not, and the `visual` text carries the equipment below the cut.
let keptFromTop = 0.5

let portraitSize = 768, 1024
let pageSize = 1024, 768

/// A book's front cover (#38): upright, like a portrait.
let coverSize = 768, 1024

/// At most this many characters (and so references) in a page image.
let maxCast = 4

/// The default art style (Phase 0: engraving). A story's own `Bible.ArtStyle`, fixed at creation, wins when set.
let engraving =
    "hand-coloured woodcut engraving, bold ink linework, cross-hatching, limited earthy palette, old fairy-tale book plate"

/// Signs render gibberish and a fake signature appears in corners without this.
let noText = "No text, no lettering, no signature."

/// The portraits face the viewer, so the painter is told where faces turn. "Every face" of one person alone drew a second one.
let staging (cast: Character list) =
    match cast with
    | [] -> "Show the action in mid-movement, seen from the side."
    | [ one ] ->
        $"A candid moment in mid-movement, seen from the side. {one.Name} is drawn once, the face in profile, busy with the act and not looking out of the picture."
    | _ ->
        "A candid moment in mid-movement, seen from the side. Every face is in profile or three-quarter view, turned to what that person looks at; nobody looks out of the picture."

let styleOf (bible: WorldBible) = if String.IsNullOrWhiteSpace bible.ArtStyle then engraving else bible.ArtStyle.Trim()

/// A named art style the wizard offers (#10). `Prompt` is the fixed text every picture of the story is drawn with.
/// A story stores only the key, and resolves it at each draw: a shipped preset's prompt never changes (a revised
/// style gets a new key), or a story's later pictures would not match its earlier ones.
type StylePreset =
    { Key: string
      Name: string
      Prompt: string }

/// The presets, the default first. Engraving is the Phase 0 pick; watercolour and gouache are the Phase 0 samples
/// (`spikes/s2-comfy/bakeoff.py`); ink and wash and illuminated are new. Only engraving is measured (DECISIONS 9 Dec).
let styles: StylePreset list =
    [ { Key = "engraving"
        Name = "Woodcut engraving"
        Prompt = engraving }
      { Key = "watercolour"
        Name = "Watercolour"
        Prompt =
          "storybook illustration, loose watercolour and ink, soft washes, visible paper texture, warm muted palette" }
      { Key = "gouache"
        Name = "Gouache"
        Prompt =
          "classic children's book illustration, opaque gouache painting, rich colour, gentle lighting, painterly brushwork" }
      { Key = "ink-and-wash"
        Name = "Ink and wash"
        Prompt =
          "pen and ink drawing with grey ink wash, fine confident linework, soft tonal washes, sparse touches of colour, old storybook plate" }
      { Key = "illuminated"
        Name = "Illuminated manuscript"
        Prompt =
          "medieval illuminated manuscript miniature, flat bright colours, gold leaf highlights, fine black outlines, patterned background" } ]

/// The preset a new story starts with.
let defaultStyle = styles.Head

let tryStyle (key: string) = styles |> List.tryFind (fun preset -> preset.Key = key)

/// The style a story's pictures are drawn in: its header's preset (`StoryHeader.Style`), else (a story begun before
/// presets, a tale, or a key no longer known) its world bible's own style.
let styleFor (preset: string option) (bible: WorldBible) =
    preset
    |> Option.bind tryStyle
    |> Option.map _.Prompt
    |> Option.defaultWith (fun () -> styleOf bible)

// ---------- Seeds ----------

/// A seed that is the same on every run and machine (`hash` and GetHashCode are randomised per process): the first
/// 8 bytes of SHA-256 over the parts, kept to 53 bits so any JSON reader holds it exactly.
let seedOf (parts: string list) =
    let digest = SHA256.HashData(Encoding.UTF8.GetBytes(String.Join("|", parts)))
    BinaryPrimitives.ReadUInt64BigEndian(ReadOnlySpan<byte>(digest)) &&& ((1UL <<< 53) - 1UL)

let pageSeed (storyId: string) (page: int) = seedOf [ storyId; "page"; string page ]

let portraitSeed (storyId: string) (CharacterId id) = seedOf [ storyId; "portrait"; id ]

let coverSeed (storyId: string) = seedOf [ storyId; "cover" ]

// ---------- Graphs ----------

/// A portrait already in ComfyUI's input folder, and its size in pixels (ImageCrop takes pixels).
type Reference =
    { Image: string
      Width: int
      Height: int }

type Picture =
    {
        Prompt: string
        Seed: uint64
        Width: int
        Height: int
        /// Cited in the prompt as <ref_image_0>, <ref_image_1>, ... in this order.
        References: Reference list
    }

let private textEncoder (device: string) =
    node "text-encoder" "CLIPLoader" [ "clip_name", Text textEncoderModel; "type", Text "flux3"; "device", Text device ]

/// The text encoder, on the GPU, reads each prompt into a file of its own (a name never used before, and the prompt).
/// `scripts/dev.ps1` starts ComfyUI with this output subfolder as a place `ConditioningLoader` reads (comfy/words.yaml).
let wordsGraph (prompts: (string * string) list) : Graph =
    textEncoder "default"
    :: (prompts
        |> List.collect (fun (name, prompt) ->
            [ node $"prompt-{name}" "CLIPTextEncode" [ "clip", link "text-encoder"; "text", Text prompt ]
              node
                  $"words-{name}"
                  "SaveConditioning"
                  [ "conditioning", link $"prompt-{name}"; "filename_prefix", Text $"words/{name}" ] ]))

/// The file SaveConditioning makes for a name it has not seen.
let wordsFile (name: string) = $"{name}_00001_.safetensors"

/// FLUX.3 klein (distilled, int8), from the official image_flux3_klein_distilled_image_edit template (prompt
/// upsampler and layout boxes left out). With references: each is loaded, cropped to its top `keptFromTop` and fed
/// to ReferenceMultiLatent, whose outputs 0 and 1 are the positive and negative conditioning.
/// `words`: the file its prompt was read into (`wordsGraph`). The graph then names no text encoder, so ComfyUI cannot
/// load one beside FLUX.3. None: the text encoder reads the prompt on the CPU, ~7 s slower.
let graph (words: string option) (picture: Picture) : Graph =
    let loaders =
        [ node "model" "UNETLoader" [ "unet_name", Text unetModel; "weight_dtype", Text "default" ]
          node "vae" "VAELoader" [ "vae_name", Text vaeModel ] ]

    let prompt =
        match words with
        | Some file -> [ node "prompt" "ConditioningLoader" [ "conditioning_name", Text file ] ]
        | None ->
            [ textEncoder "cpu"
              node "prompt" "CLIPTextEncode" [ "clip", link "text-encoder"; "text", Text picture.Prompt ] ]

    let text = prompt @ [ node "negative" "ConditioningZeroOut" [ "conditioning", link "prompt" ] ]

    let references =
        picture.References
        |> List.indexed
        |> List.collect (fun (index, reference) ->
            [ node $"reference-{index}" "LoadImage" [ "image", Text reference.Image ]
              node
                  $"reference-{index}-top"
                  "ImageCrop"
                  [ "image", link $"reference-{index}"
                    "width", Whole(int64 reference.Width)
                    "height", Whole(int64 (Math.Round(float reference.Height * keptFromTop)))
                    "x", Whole 0L
                    "y", Whole 0L ] ])

    let conditioning, positive, negative =
        match picture.References with
        | [] -> [], link "prompt", link "negative"
        | _ ->
            let images =
                picture.References
                |> List.mapi (fun index _ -> $"images.image{index}", link $"reference-{index}-top")

            [ node
                  "references"
                  "ReferenceMultiLatent"
                  ([ "positive", link "prompt"
                     "negative", link "negative"
                     "vae", link "vae"
                     "resolution", Text "resize"
                     "resolution.megapixels", Number referenceMegapixels ]
                   @ images) ],
            Link("references", 0),
            Link("references", 1)

    let sampling =
        [ node
              "latent"
              "EmptyFlux2LatentImage"
              [ "width", Whole(int64 picture.Width)
                "height", Whole(int64 picture.Height)
                "batch_size", Whole 1L ]
          node
              "sampler"
              "KSampler"
              [ "model", link "model"
                "positive", positive
                "negative", negative
                "latent_image", link "latent"
                "seed", Seed picture.Seed
                "steps", Whole(int64 steps)
                "cfg", Number 1.0
                "sampler_name", Text "euler"
                "scheduler", Text "simple"
                "denoise", Number 1.0 ]
          node "decode" "VAEDecode" [ "samples", link "sampler"; "vae", link "vae" ]
          node "save" "SaveImage" [ "images", link "decode"; "filename_prefix", Text "rpggen" ] ]

    loaders @ text @ references @ conditioning @ sampling

// ---------- Prompts ----------

/// What a character looks like: the frozen `Visual`, or the current description when a sheet has none.
let looks = Portraits.looks

let private sentence = Portraits.sentence

/// Peoples a character may belong to, longest first so "half-elf" wins over "elf". Human is left out: it is what
/// FLUX draws anyway. "dwarven" and "elven" count only before a person: "a dwarven warhammer" says nothing of who
/// holds it.
let private kindPattern =
    @"\b((half-elf|half-orc|hobgoblin|dragonborn|halfling|tiefling|goliath|dwarf|elf|gnome|orc|goblin|kobold)\b(?!['’-])"
    + @"|(dwarven|elven)(?=\s+(woman|man|girl|boy|female|male|lady)\b))"

let private kindWords = Regex(kindPattern, RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant)

/// A `Concept` says who someone is, so there "dwarven" or "elven" also counts when it leads, after at most an article
/// and one more word: "a grim dwarven cleric", but not "a smith with a dwarven hammer".
let private conceptKindWords =
    Regex(
        kindPattern + @"|(?<=^\s*(?:(?:a|an|the)\s+)?(?:[\w-]+,?\s+)?)\b(dwarven|elven)\b(?!['’-])",
        RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
    )

/// Is the look only the name, as a creature of the arc's has (#258)? Then nothing more is known of what it is.
let private nameAlone (character: Character) = (Portraits.frozen character).TrimEnd '.' = character.Name

/// How a cast member is cited: a creature known only by its name is not called a person.
let private citation (index: int) (character: Character) =
    let what = if nameAlone character then "figure" else "person"
    $"{character.Name} is the {what} in <ref_image_{index}>"

/// Who a character is before what they wear (#112): a woman, a man or a person by their pronouns when they are one person
/// (`Portraits.personNoun`, #311), else "female" or "male", true of a dragon too; then their people, read from their own
/// words ("a woman, a dwarf"). FLUX drew "stocky dwarf woman with braided auburn beard-locks" as a bearded man: the
/// features outweighed the one word "woman" in the middle. None when neither is known, and the prompt is the look alone.
let lead (character: Character) =
    let article (word: string) = if "aeiou".Contains word[0] then $"an {word}" else $"a {word}"

    let kind =
        Portraits.firstIn kindWords conceptKindWords character
        |> Option.map (function
            | "dwarven" -> "dwarf"
            | "elven" -> "elf"
            | word -> word)

    let who =
        match character.Pronouns, Portraits.personNoun character with
        | None, _ -> Portraits.olderNoun character |> Option.map article
        | _, Some noun -> Some(article noun)
        | Some Pronouns.She, None -> Some "female"
        | Some Pronouns.He, None -> Some "male"
        | Some(Pronouns.They | Pronouns.It), None -> None

    if nameAlone character then
        None
    else
        match Option.toList who @ (kind |> Option.map article |> Option.toList) with
        | [] -> None
        | parts -> Some(String.concat ", " parts)

/// A character's name and look, with their `lead` first when they have one: "Hilde, a woman, a dwarf. Stocky dwarf
/// woman with ..." (`separator` is ", " on a portrait, ": " in a page's cast).
let private named (separator: string) (character: Character) =
    let look = sentence (looks character)

    match lead character with
    | Some lead when look <> "" -> $"{character.Name}{separator}{lead}. {Char.ToUpperInvariant look[0]}{look[1..]}"
    | Some lead -> $"{character.Name}{separator}{lead}."
    | None -> $"{character.Name}{separator}{look}"

let portraitPrompt (style: string) (character: Character) =
    let who = named ", " character
    $"Full-length character portrait, standing, plain parchment background, facing the viewer. {who} Style: {sentence style} {noText}"

/// The light the clock gives (#373).
let partOfDay (GameTime minutes) =
    match minutes % 1440 / 60 with
    | 5
    | 6 -> "at dawn"
    | hour when hour >= 7 && hour < 17 -> "in daylight"
    | 17
    | 18
    | 19 -> "at dusk"
    | _ -> "at night"

/// Words that say what light a picture has: the shot's own light stands, whatever the clock says.
let private ownLight =
    Regex(
        @"\b(dawn|dusk|daybreak|sunrise|sunset|twilight|noon|midday|midnight|morning|afternoon|evening|night|nighttime|daylight|sunlight|sunlit|moon|moonlight|moonlit|starlight)\b",
        RegexOptions.IgnoreCase
    )

/// Where the page's picture is set, for `pagePrompt`: the place's look, unless it shows the outside of a place the people
/// are inside, or the other way round (#374); then, under the open sky, the time of day and the weather (#373). Without
/// a `PictureSetting` (older pages, no answer): the look alone.
let settingOf (world: World) (shot: Shot) (setting: PictureSetting option) =
    [ match World.tryLocation world.PartyLocation world with
      | Some place when not (String.IsNullOrWhiteSpace place.Visual) && setting |> Option.forall _.LookFits ->
          $"The place: {sentence place.Visual}"
      | _ -> ()

      match setting with
      | Some setting when setting.UnderSky ->
          if ownLight.IsMatch $"{shot.Shot} {shot.Mood}" then
              "Outdoors."
          else
              $"Outdoors, {partOfDay world.Clock}."

          if not (String.IsNullOrWhiteSpace world.Weather) then
              $"The weather: {sentence world.Weather}"
      | Some setting when not setting.LookFits -> "Indoors, with a roof or rock overhead."
      | _ -> () ]

/// The page image's prompt; `setting` is `settingOf`. The cast is in reference order: the first is <ref_image_0>.
let pagePrompt (style: string) (shot: Shot) (setting: string list) (cast: Character list) =

    let mood =
        Some shot.Mood
        |> Option.filter (String.IsNullOrWhiteSpace >> not)
        |> Option.map (fun mood -> $"Mood: {sentence mood}")

    let who =
        match cast with
        | [] -> []
        | _ ->
            let cited = cast |> List.mapi citation |> String.concat "; "

            let described = cast |> List.map (named ": ")
            [ $"{cited}; keep their faces, hair, clothes and equipment." ] @ described

    [ sentence shot.Shot ] @ setting @ Option.toList mood @ [ staging cast ]
    |> fun parts -> parts @ who @ [ "Clear, natural anatomy."; $"Style: {sentence style}"; noText ]
    |> String.concat " "

/// The front cover's prompt (#38): the party (in reference order) at the first place, composed as an old book's cover.
/// The title is the tale's theme, never lettered: FLUX renders lettering as gibberish (`noText`), so the library sets
/// the title over the picture itself.
let coverPrompt (style: string) (title: string) (place: Location option) (cast: Character list) =
    let theme = $"The front cover illustration of an old storybook, the tale of {title.Trim()}."

    let where =
        place
        |> Option.map (fun place ->
            if String.IsNullOrWhiteSpace place.Visual then
                $"The place: {sentence place.Name}"
            else
                $"The place: {place.Name}, {sentence place.Visual}")

    let who =
        match cast with
        | [] -> [ "The place alone, wide and inviting, seen from the road that leads into it." ]
        | _ ->
            let cited = cast |> List.mapi citation |> String.concat "; "

            let described = cast |> List.map (named ": ")

            [ "The travellers stand together in the lower half, looking out at the reader, the place rising behind them."
              $"{cited}; keep their faces, hair, clothes and equipment." ]
            @ described

    [ Some theme; where ]
    |> List.choose id
    |> fun parts ->
        parts
        @ who
        @ [ "Leave calm open space at the top of the picture."
            "Clear, natural anatomy."
            $"Style: {sentence style}"
            noText ]
    |> String.concat " "

// ---------- Which page, who is in it ----------

let private idText (CharacterId id) = id

/// Does the shot name this person? Their id, their name's last word (the noun: "Tam", "the guards") or any other name
/// word written as the name writes it ("Old" in "Old Tam"). A common word of a name in lower case ("an old jetty") names
/// nobody (#153); Cues.namesSomeone is looser, for rules that read a player's words.
let private namedInShot (shot: string) (character: Character) =
    let nameWords = Regex.Matches(character.Name, "[A-Za-z0-9]+") |> Seq.map _.Value |> List.ofSeq

    let writtenAsNamed (word: string) = Regex.IsMatch(shot, Cues.boundedPattern "A-Za-z0-9" word)

    let distinctive =
        nameWords
        |> List.indexed
        |> List.filter (fun (index, word) -> index = nameWords.Length - 1 || writtenAsNamed word)
        |> List.map snd

    Cues.namesSomeone (String.concat " " distinctive) (idText character.Id) shot

/// A party member present and able: drawn on every page.
let private standing (world: World) (character: Character) =
    List.contains character.Id world.Party && character.Life = Alive

/// The people present whom the players can see (never anyone hidden, #238: their name and looks would reach the
/// served `ImagePrompt`), party members first in sheet order, then everyone else (List.sortBy is stable).
let private presentInOrder (world: World) =
    let sheetOrder (character: Character) =
        world.Party |> List.tryFindIndex ((=) character.Id) |> Option.defaultValue Int32.MaxValue

    PlayersView.present world |> List.sortBy sheetOrder

/// The people present outside the standing party (a fallen member included), in sheet order: those a shot may or
/// may not show (docs/design/picture-cast.md, #183).
let outsideParty (world: World) = presentInOrder world |> List.filter (standing world >> not)

/// The people outside the standing party whom the shot names: the name match's choice among them (#183), in sheet
/// order.
let namedOutside (world: World) (shot: string) = outsideParty world |> List.filter (namedInShot shot) |> List.map _.Id

/// Words for the party as a whole: a shot with one shows also the members it does not name.
let private wholeParty =
    Regex(@"\b(party|companions?|heroes|adventurers|travell?ers|others)\b", RegexOptions.IgnoreCase)

/// The party members the picture shows: all who stand, but a shot that names some of them and not the whole party shows
/// only those (#375: a hero whom the shot left out was drawn as the stranger in it, or twice).
let private partyShown (world: World) (shot: string) =
    let party = presentInOrder world |> List.filter (standing world)

    match party |> List.filter (fun hero -> PlayersView.named hero.Name shot) with
    | [] -> party
    | _ when wholeParty.IsMatch shot -> party
    | named -> named

/// The page image's cast, in reference order, at most `maxCast`. `chosen` is the cast question's answer (#183,
/// `Page.Cast`): with it, the party members shown (`partyShown`, sheet order), then the chosen people present outside it in the places
/// left, and always at least one of them when any is chosen. When the party is too many for the places (a companion
/// makes five, #224), the last members whom the shot does not name are left out first (#324). Without it
/// (older pages, the question off or unanswered), the people present whom the shot names, then the other party members
/// shown. Nobody else: an unnamed bystander or a fallen member who is neither chosen nor named is not drawn.
let cast (world: World) (shot: string) (chosen: CharacterId list option) =
    match chosen with
    | Some ids ->
        let party = partyShown world shot

        let picked = outsideParty world |> List.filter (fun character -> List.contains character.Id ids)

        let others = picked |> List.truncate (max (min 1 picked.Length) (maxCast - party.Length))

        let drawn =
            party
            |> List.sortBy (namedInShot shot >> not)
            |> List.truncate (maxCast - others.Length)
            |> List.map _.Id

        (party |> List.filter (fun character -> List.contains character.Id drawn)) @ others
    | None ->
        let named, unnamed = presentInOrder world |> List.partition (namedInShot shot)
        let shown = partyShown world shot

        named @ (unnamed |> List.filter (fun character -> List.contains character shown))
        |> List.truncate maxCast

/// The cast question's answer from each person's odds in every order (#183): a person is chosen when the mean YES
/// share over the orders is at least 0.5. None when any person's odds are missing in some order: the page keeps the
/// name match.
let chosenFrom (odds: (CharacterId * Map<string, float> option list) list) =
    odds
    |> List.traverseOptionM (fun (id, answers) ->
        match Odds.sharesInEveryOrder [ "YES"; "NO" ] answers with
        | Some orders -> Some(id, orders |> List.averageBy (fun order -> order "YES") >= 0.5)
        | None -> None)
    |> Option.map (List.filter snd >> List.map fst)

/// The page's shot, or for the opening page (which has none) the party arriving at the starting place.
let shotOf (page: Page) (world: World) =
    match page.Shot with
    | Some shot -> shot
    | None ->
        let party = world.Party |> List.choose (fun id -> World.tryCharacter id world) |> List.map _.Name

        let names =
            match List.rev party with
            | [] -> "Travellers"
            | [ only ] -> only
            | last :: others -> String.Join(", ", List.rev others) + " and " + last

        let place =
            World.tryLocation world.PartyLocation world
            |> Option.map _.Name
            |> Option.defaultValue "a new place"

        { Shot = $"A wide shot: {names} arrive at {place}."
          Mood = "" }

/// The world as it stood when page `number` was written (its events included): later pages can kill, move and add
/// people, so the final world would give the wrong cast and place for an earlier page. Without the secret roles of the
/// people the arc made (#258): a picture's `lead` reads a Concept.
let worldAt (pages: Page list) (number: int) =
    let shown = pages |> List.filter (fun page -> page.Number <= number)
    Evolve.ofPages shown |> PlayersView.roleless shown

// ---------- Files ----------

/// Paths inside the story folder, with forward slashes (they go into Page.Image and to the browser). A character's
/// first portrait; later looks have their own (Portraits.path).
let portraitPath = Portraits.original

let pagePath = Store.picturePath

/// Width and height from a PNG's header (IHDR is always the first chunk).
let pngSize (bytes: byte array) : Result<int * int, string> =
    let signature = [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |]

    if bytes.Length < 24 || bytes[0..7] <> signature || Encoding.ASCII.GetString(bytes, 12, 4) <> "IHDR" then
        Error "not a PNG"
    else
        Ok(
            BinaryPrimitives.ReadInt32BigEndian(ReadOnlySpan<byte>(bytes, 16, 4)),
            BinaryPrimitives.ReadInt32BigEndian(ReadOnlySpan<byte>(bytes, 20, 4))
        )

let private absolute (folder: string) (relative: string) =
    Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar))

let private readFile (path: string) =
    task {
        try
            let! bytes = File.ReadAllBytesAsync path
            return Ok bytes
        with error ->
            return Error $"cannot read {path}: {error.Message}"
    }

/// Write a picture whole: through `path.part`, moved into place (Store.writeWhole, #240).
let private writeFile (path: string) (bytes: byte array) =
    task {
        try
            Store.writeWhole path bytes
            return Ok()
        with error ->
            return Error $"cannot write {path}: {error.Message}"
    }

/// The story's pictures that no page or character owns any more (after a tear-out): page pictures past its last
/// page, and portraits of looks the pages no longer have: those of characters it no longer has (a character made
/// again under the same id gets a new portrait) and of torn-out changes of look (#44). Paths relative to the story
/// folder.
let stale (folder: string) (pages: Page list) =
    let lastPage = pages |> List.fold (fun last page -> max last page.Number) -1
    let portraits = Portraits.allPaths pages

    let pictures (subfolder: string) (isStale: string -> bool) =
        let directory = Path.Combine(folder, subfolder)

        if Directory.Exists directory then
            Directory.GetFiles(directory, "*.png", SearchOption.AllDirectories)
            |> Array.map (fun path -> $"{subfolder}/" + Path.GetRelativePath(directory, path).Replace('\\', '/'))
            |> Array.filter isStale
            |> Array.sort
            |> List.ofArray
        else
            []

    let pastTheLastPage (relative: string) =
        match Int32.TryParse(Path.GetFileNameWithoutExtension relative) with
        | true, number -> number > lastPage
        | _ -> false

    pictures "pages" pastTheLastPage @ pictures "portraits" (portraits.Contains >> not)

/// Delete the stale pictures of a story (see `stale`), trying every one: Ok with the paths removed, or Error with
/// why each one that could not be deleted (a locked file) stayed. The others are deleted all the same (#71).
let prune (root: Store.StoriesRoot) (story: Store.Story) : Result<string list, string list> =
    let folder = Store.folder root story.Header.Id

    stale folder story.Pages
    |> List.traverseResultA (fun relative ->
        try
            File.Delete(absolute folder relative)
            Ok relative
        with error ->
            Error $"cannot delete {relative}: {error.Message}")

// ---------- Making them ----------

/// One story page's pictures: the paths are relative to the story folder.
type Illustration =
    {
        Image: string // for Page.Image
        Prompt: string // for Page.ImagePrompt
        Seed: uint64
        Cast: CharacterId list
        /// Portraits made by this call (the others were on disk already).
        Portraits: string list
        Timings: Map<string, float> // words, portrait-<id>, page, free (seconds)
        /// Why the text encoder worked on the CPU for one of the pictures; None when the GPU did them all.
        WordsOnCpu: string option
        /// MiB in use on the GPU before the pictures (0: no reading).
        GpuBefore: int
        /// MiB in use after the eviction, or why ComfyUI did not give the memory back (the pictures are made either way).
        Freed: Result<int, string>
    }

/// MiB in use on the device: Gpu.used outside tests.
type GpuReading = CancellationToken -> Threading.Tasks.Task<Result<int, string>>

/// ComfyUI's input subfolder for our references.
let private inputFolder = "rpggen"

/// The name a portrait is uploaded under: unique to the story (every story has its own "mira") and to the look
/// (portraits/mira.png -> <story>-mira.png, portraits/mira/<hash>.png -> <story>-mira-<hash>.png).
let uploadName (storyId: string) (relative: string) =
    let inPortraits =
        if relative.StartsWith "portraits/" then relative.Substring "portraits/".Length else relative

    $"{storyId}-{inPortraits.Replace('/', '-')}"

/// Upload a portrait (`relative`) for a page's references.
let private uploadReference client (folder: string) (storyId: string) (relative: string) ct =
    taskResult {
        let! bytes = readFile (absolute folder relative)
        let! width, height = pngSize bytes
        let! image = Comfy.upload client inputFolder (uploadName storyId relative) bytes ct

        return
            ({ Image = image
               Width = width
               Height = height }
            : Reference)
    }

/// After /free, the GPU must come back to within this of where it was before the page (PLAN: idle + 1.5 GB; ComfyUI
/// keeps ~0.6 GB of CUDA context once it has run).
let freedMargin = 1536

/// Evict ComfyUI's models and wait until the device's memory is back to `before` + `freedMargin` MiB. Sent again each second
/// (FreeTimeout / 30): ComfyUI misses a /free that comes while it tidies up after a prompt, and one failed reading says
/// little. Without a reading `before` nothing shows when the memory is back, so it takes the whole FreeTimeout. A
/// ComfyUI that is not running has nothing to give back, and is not waited for (#479). On its own token: a caller who
/// cancelled the pictures still needs the memory back.
let freeAndSettle (client: Client) (gpuUsed: GpuReading) (before: Result<int, string>) =
    task {
        let limit = client.Settings.FreeTimeout
        let clock = client.Settings.Clock
        let again = limit / 30.0
        use bounded = new CancellationTokenSource(limit + TimeSpan.FromSeconds 5.0)
        let started = clock.GetTimestamp()

        let! last =
            taskSeq {
                while clock.GetElapsedTime started < limit && not bounded.IsCancellationRequested do
                    let sent = clock.GetTimestamp()

                    let! back =
                        taskResult {
                            do! Comfy.free client bounded.Token
                            let! before = before

                            return!
                                Gpu.waitUntilAtMost
                                    clock
                                    gpuUsed
                                    (before + freedMargin)
                                    (TimeSpan.FromMilliseconds 200.0)
                                    again
                                    bounded.Token
                        }

                    yield back

                    let left = again - clock.GetElapsedTime sent

                    if Result.isError back && left > TimeSpan.Zero then
                        do! Threading.Tasks.Task.Delay(left, clock)
            }
            |> TaskSeq.takeWhileInclusive (function
                | Error error -> not (error.StartsWith Comfy.notRunning)
                | Ok _ -> false)
            |> TaskSeq.tryLast

        return
            last
            |> Option.defaultValue (Error "no time")
            |> Result.mapError (fun error ->
                if error.StartsWith Comfy.notRunning then
                    error
                else
                    $"{error}; /free sent for {limit.TotalSeconds} s")
    }

/// Room the text encoder needs on the GPU, MiB: 4,632 of weights, ~600 of CUDA context, and space to work.
let encoderRoom = 6144

/// What FLUX.3 adds at its highest, MiB: 7,417 measured (#34), with one to four references.
let fluxRoom = 7500

/// How the Error starts when FLUX.3 would go over the ceiling: nothing was drawn, and later there may be room.
let noRoom = "no room for FLUX.3"

/// Wait a moment until FLUX.3 fits under the hard ceiling. The ceiling comes before a picture: the text encoder still on the
/// card, or another program, means none now (#34). With no reading at all before the pictures there is nothing to judge by.
let private roomForFlux (client: Client) (gpuUsed: GpuReading) (before: Result<int, string>) (ct: CancellationToken) =
    match before with
    | Error _ -> TaskResult.ok ()
    | Ok _ ->
        Gpu.waitUntilAtMost
            client.Settings.Clock
            gpuUsed
            (Gpu.ceilingMiB - fluxRoom)
            (TimeSpan.FromMilliseconds 200.0)
            (client.Settings.FreeTimeout / 6.0)
            ct
        |> TaskResult.map ignore
        |> TaskResult.mapError (fun error -> if ct.IsCancellationRequested then error else $"{noRoom}: {error}")

/// The way through the GPU's text encoder gets less time than a picture may take: past it the CPU still has its turn.
let private briefly (client: Client) =
    { client with
        Settings =
            { client.Settings with
                ImageTimeout = min client.Settings.ImageTimeout (TimeSpan.FromMinutes 2.0) } }

/// Have the GPU's text encoder read every prompt into a file and leave the card again, before FLUX.3 comes. The file of
/// each prompt, or why the CPU must read them: no room, no reading, a failure, or memory that did not come back.
let private readWords (client: Client) (gpuUsed: GpuReading) (before: Result<int, string>) (prompts: string list) ct =
    taskResult {
        use _span = Telemetry.workSpan "words"
        let! used = before

        do!
            used + encoderRoom <= Gpu.targetMiB
            |> Result.requireTrue $"no room for the text encoder: {used} MiB in use"

        let named = prompts |> List.map (fun prompt -> Guid.NewGuid().ToString "N", prompt)
        let! read = Comfy.finish (briefly client) (wordsGraph named) ct |> Task.map Ok
        // Also after a failure: the encoder may be on the card.
        let! _ = freeAndSettle client gpuUsed before
        let! _ = read
        return named |> List.map (fun (name, prompt) -> prompt, wordsFile name) |> Map.ofList
    }

/// Draw `picture` into `relative` (inside the story folder) from its words file, or with the CPU reading the prompt. `kind` is
/// "portrait", "page" or "cover". Its seconds, and the words for the next picture: after a file that did not do, why, so the rest go straight to the CPU.
let private draw
    client
    (kind: string)
    (words: Result<Map<string, string>, string>)
    (folder: string)
    (relative: string)
    (picture: Picture)
    (ct: CancellationToken)
    =
    taskResult {
        use span = Telemetry.workSpan "draw"
        span.Tag("rpggen.picture", kind)
        let started = Diagnostics.Stopwatch.StartNew()

        let! fromFile =
            words
            |> Result.map (Map.find picture.Prompt)
            |> TaskResult.ofResult
            |> TaskResult.bind (fun file -> Comfy.run (briefly client) (graph (Some file) picture) ct)
            |> Task.map Ok

        let! made =
            match fromFile with
            | Ok made -> TaskResult.ok made
            | Error _ when ct.IsCancellationRequested -> TaskResult.error "cancelled"
            | Error _ -> Comfy.run client (graph None picture) ct

        let path = absolute folder relative
        do! writeFile path made.Bytes
        // Else the page would show a broken picture for good; without one the reader can ask for it again (#594).
        do! Store.isWholePng path |> Result.requireTrue "ComfyUI's picture is not a whole PNG"
        return Math.Round(started.Elapsed.TotalSeconds, 2), (fromFile |> Result.bind (fun _ -> words))
    }

/// The portrait of a character as they look now (`Portraits.drawn`).
let private portraitOf (style: string) (storyId: string) (character: Character) : Picture =
    let width, height = portraitSize

    { Prompt = portraitPrompt style character
      Seed = portraitSeed storyId character.Id
      Width = width
      Height = height
      References = [] }

/// Draw a picture of `people` by their `looks` (#44: those on a page) into `relative`: the words read first (`readWords`),
/// then their missing portraits made, then the picture with their portraits as references, in cast order. `compose` gives
/// it without references, from the cast as drawn; its seconds, those of reading the words included, are under `stage`.
let private paint
    (client: Client)
    (gpuUsed: GpuReading)
    (folder: string)
    (storyId: string)
    (looks: Map<CharacterId, string * Portraits.Look>)
    (style: string)
    (people: Character list)
    (relative: string)
    (stage: string)
    (compose: Character list -> Picture)
    (before: Result<int, string>)
    ct
    =
    taskResult {
        let sitters =
            people
            |> List.map (fun character ->
                match looks |> Map.tryFind character.Id with
                | Some(path, look) -> path, Portraits.drawn look character
                | None -> portraitPath character.Id, character)

        let picture = compose (List.map snd sitters)

        let missing =
            sitters
            // A 0-byte or cut-short portrait (a crash mid-write) is missing, and drawn again (#240).
            |> List.filter (fun (path, _) -> not (Store.isWholePng (absolute folder path)))
            |> List.map (fun (path, character) ->
                path, $"portrait-{idText character.Id}", portraitOf style storyId character)

        let reading = Diagnostics.Stopwatch.StartNew()
        let prompts = (missing |> List.map (fun (_, _, portrait) -> portrait.Prompt)) @ [ picture.Prompt ]
        let! words = readWords client gpuUsed before prompts ct |> Task.map Ok
        let wordsSeconds = Math.Round(reading.Elapsed.TotalSeconds, 2)

        let room () =
            task {
                use _span = Telemetry.workSpan "room"
                return! roomForFlux client gpuUsed before ct
            }

        do!
            room ()
            |> TaskResult.mapError (fun error ->
                match words with
                | Error doubt when error <> "cancelled" -> $"{error} (the text encoder: {doubt})"
                | _ -> error)

        let! words, portraitSeconds =
            missing
            |> List.fold
                (fun drawn (path, stage, portrait) ->
                    taskResult {
                        let! words, timings = drawn
                        let! seconds, words = draw client "portrait" words folder path portrait ct
                        return words, timings @ [ stage, seconds ]
                    })
                (TaskResult.ok (words, []))

        let! references =
            sitters |> List.traverseTaskResultM (fun (path, _) -> uploadReference client folder storyId path ct)

        let! seconds, words = draw client stage words folder relative { picture with References = references } ct

        return
            { Image = relative
              Prompt = picture.Prompt
              Seed = picture.Seed
              Cast = sitters |> List.map (fun (_, character) -> character.Id)
              Portraits = missing |> List.map (fun (path, _, _) -> path)
              Timings = Map([ "words", wordsSeconds; stage, Math.Round(wordsSeconds + seconds, 2) ] @ portraitSeconds)
              WordsOnCpu = words |> Result.either (fun _ -> None) Some
              GpuBefore = before |> Result.defaultValue 0
              Freed = Ok 0 } // filled in by `evicting`
    }

/// What a page's picture shows, from the page, the world, the shot and the people drawn (#662, `SceneStep`): the words, and the
/// same people from left to right. FLUX.3 places the portraits in the order it is given them, whatever the words say: three people
/// in another order came out as each other or twice, 6 times of 6, and never in this one. None: the shot as it is.
type Describe =
    Page
        -> World
        -> Shot
        -> Character list
        -> System.Threading.CancellationToken
        -> System.Threading.Tasks.Task<(string * Character list) option>

/// The shot as it is.
let asWritten: Describe = fun _ _ _ _ _ -> System.Threading.Tasks.Task.FromResult None

let private illustrate
    (describe: Describe)
    client
    gpuUsed
    (folder: string)
    (story: Store.Story)
    (number: int)
    before
    ct
    =
    taskResult {
        let! page =
            story.Pages
            |> List.tryFind (fun page -> page.Number = number)
            |> Result.requireSome $"story {story.Header.Id} has no page {number}"

        // As the players saw it then: what the arc made and no page had named is hidden (PlayersView, #238).
        let shown = story.Pages |> List.filter (fun page -> page.Number <= number)
        let world = PlayersView.world shown (worldAt story.Pages number)
        let style = styleFor story.Header.Style world.Bible
        let shot = shotOf page world

        let people = cast world shot.Shot page.Cast
        let width, height = pageSize
        let! scene = describe page world shot people ct |> Task.map Ok


        let told, people =
            match scene with
            | Some(words, people) -> { shot with Shot = words }, people
            | None -> shot, people

        let compose drawn : Picture =
            { Prompt = pagePrompt style told (settingOf world shot page.Setting) drawn
              Seed = pageSeed story.Header.Id number
              Width = width
              Height = height
              References = [] }

        return!
            paint
                client
                gpuUsed
                folder
                story.Header.Id
                (Portraits.at story.Pages number)
                style
                people
                (pagePath number)
                "page"
                compose
                before
                ct
    }

/// Where a story's cover is drawn, relative to its folder (#38).
let coverPath = "cover.png"

/// The cover's party: those standing in the party on the opening page, in sheet order, at most `maxCast`.
let coverCast (world: World) =
    world.Party
    |> List.choose (fun id -> World.tryCharacter id world)
    |> List.filter (fun character -> character.Life = Alive)
    |> List.truncate maxCast

let private drawCover client gpuUsed (folder: string) (story: Store.Story) before ct =
    taskResult {
        do! Result.requireFalse $"story {story.Header.Id} has no opening page" story.Pages.IsEmpty
        // The opening page's world: a cover drawn late for an old story still shows how the tale began.
        let opening = story.Pages |> List.map _.Number |> List.min
        let world = worldAt story.Pages opening
        let style = styleFor story.Header.Style world.Bible
        let width, height = coverSize

        let compose drawn : Picture =
            { Prompt = coverPrompt style story.Header.Title (World.tryLocation world.PartyLocation world) drawn
              Seed = coverSeed story.Header.Id
              Width = width
              Height = height
              References = [] }

        return!
            paint
                client
                gpuUsed
                folder
                story.Header.Id
                (Portraits.at story.Pages opening)
                style
                (coverCast world)
                coverPath
                "cover"
                compose
                before
                ct
    }

/// Somebody's portrait alone, as they look on the last page and as the players know them: the same picture that a page's drawing makes of
/// them first, so none is drawn again there.
let private drawPortrait client gpuUsed (folder: string) (story: Store.Story) (who: CharacterId) before ct =
    taskResult {
        let last = story.Pages |> List.map _.Number |> List.max
        let world = PlayersView.world story.Pages (worldAt story.Pages last)
        let! character = world.Characters.TryFind who |> Result.requireSome $"nobody is {idText who}"

        let! path, look =
            Portraits.at story.Pages last |> Map.tryFind who |> Result.requireSome "they have no look"

        let style = styleFor story.Header.Style world.Bible
        let compose _ = portraitOf style story.Header.Id (Portraits.drawn look character)
        return! paint client gpuUsed folder story.Header.Id Map.empty style [] path "portrait" compose before ct
    }

/// The longest one picture may take: `longestDrawing` for a portrait alone.
let longestOf (images: int) (settings: Comfy.Settings) =
    settings.ImageTimeout * float images + settings.FreeTimeout + TimeSpan.FromMinutes 5.0

/// The longest a page's pictures may take before the server gives up on them (#68): every image at its own
/// ImageTimeout (the page and up to `maxCast` new portraits), the eviction, and room for the GPU readings, the text encoder and uploads.
/// Bounds a drawing whose GPU reading or HTTP call hangs, so the picture lock and the story's pen come back.
let longestDrawing (settings: Comfy.Settings) = longestOf (maxCast + 1) settings

/// Draw with FLUX.3, then evict it (/free, then wait until `gpuUsed` is back near where it was), whether or not the
/// picture was made. A made picture is returned even when the memory did not come back or could not be read (`Freed`
/// says why).
let private evicting
    (client: Client)
    (gpuUsed: GpuReading)
    (drawing: Result<int, string> -> Threading.Tasks.Task<Result<Illustration, string>>)
    (ct: CancellationToken)
    =
    task {
        let! before = gpuUsed ct
        let! illustrated = drawing before
        let freeing = Diagnostics.Stopwatch.StartNew()

        let! freed =
            task {
                use _span = Telemetry.workSpan "free"
                return! freeAndSettle client gpuUsed before
            }

        let freeSeconds = Math.Round(freeing.Elapsed.TotalSeconds, 2)

        return
            illustrated
            |> Result.map (fun illustration ->
                { illustration with
                    Timings = illustration.Timings |> Map.add "free" freeSeconds
                    Freed = freed |> Result.mapError (sprintf "ComfyUI did not free its memory: %s") })
    }

/// Illustrate one stored page: make the missing portraits of its cast as they look on it (Portraits), then the page
/// image (pages/<n>.png, replaced if there), then evict FLUX.3 (`evicting`). The returned paths are relative to the
/// story folder; the caller records them (pages.jsonl is not changed here). `gpuUsed` is Gpu.used outside tests.
let pageAs
    (describe: Describe)
    (client: Client)
    (gpuUsed: CancellationToken -> Threading.Tasks.Task<Result<int, string>>)
    (root: Store.StoriesRoot)
    (story: Store.Story)
    (number: int)
    (ct: CancellationToken)
    =
    evicting
        client
        gpuUsed
        (fun before -> illustrate describe client gpuUsed (Store.folder root story.Header.Id) story number before ct)
        ct

/// `pageAs` from the shot as the storyteller wrote it.
let page client gpuUsed root story number ct = pageAs asWritten client gpuUsed root story number ct

/// Draw the story's front cover (#38) into cover.png (replaced if there): the party standing on the opening page,
/// with their portraits as references (made if missing), at the first place, in the story's art style; then evict
/// FLUX.3 (`evicting`). The caller decides when (once per story: the server, when cover.png is missing).
let cover
    (client: Client)
    (gpuUsed: CancellationToken -> Threading.Tasks.Task<Result<int, string>>)
    (root: Store.StoriesRoot)
    (story: Store.Story)
    (ct: CancellationToken)
    =
    evicting
        client
        gpuUsed
        (fun before -> drawCover client gpuUsed (Store.folder root story.Header.Id) story before ct)
        ct

/// Draw somebody's portrait with no page's picture (#328), at the path of their newest look (`Portraits.at`), then evict FLUX.3
/// (`evicting`). The caller decides when: a trader whose counter is opened.
let portrait
    (client: Client)
    (gpuUsed: GpuReading)
    (root: Store.StoriesRoot)
    (story: Store.Story)
    (who: CharacterId)
    (ct: CancellationToken)
    =
    evicting
        client
        gpuUsed
        (fun before -> drawPortrait client gpuUsed (Store.folder root story.Header.Id) story who before ct)
        ct

/// Draw one picture that no page shows into `file`, then evict FLUX.3 (`evicting`). `idle` is called once the GPU computes nothing for it, though its memory may still
/// be coming back.
let private alone
    (client: Client)
    (gpuUsed: GpuReading)
    (stage: string)
    (file: string)
    (picture: Picture)
    (idle: unit -> unit)
    (ct: CancellationToken)
    =
    let folder = Path.GetDirectoryName file |> Option.ofObj |> Option.defaultValue "."
    let name = Path.GetFileName file
    let compose _ = picture

    evicting
        client
        gpuUsed
        (fun before ->
            task {
                let! made =
                    paint client gpuUsed folder "library" Map.empty defaultStyle.Prompt [] name stage compose before ct

                idle ()
                return made
            })
        ct

/// A portrait of somebody in no story (#634: the character library), with a portrait's own prompt and the default style.
let face client gpuUsed (file: string) (character: Character) idle ct =
    alone client gpuUsed "portrait" file (portraitOf defaultStyle.Prompt "library" character) idle ct

/// How a thing is painted (#649), alone on white paper; `web/items` holds those painted so once for every story.
let thingPrompt (words: string) =
    "A hand-coloured woodcut engraving from an old fairy-tale book: bold ink linework, cross-hatching, muted earthy colours. "
    + "One single object alone in the middle of a plain blank pure white background, the whole of it in view with room around it. "
    + $"No hands, no people, no writing, no frame, no shadow on the ground. The object: {words}"

/// A thing of a story by these words (#649).
let thing client gpuUsed (file: string) (words: string) idle ct =
    let picture =
        { Prompt = thingPrompt words
          Seed = seedOf [ "thing"; Path.GetFileName file ]
          Width = 640
          Height = 640
          References = [] }

    alone client gpuUsed "thing" file picture idle ct
