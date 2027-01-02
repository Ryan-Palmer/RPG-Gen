/// Illustration graphs, prompts, seeds and cast without ComfyUI; the whole page flow against a fake ComfyUI.
module RPGGen.Engine.Tests.IllustrateTests

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text
open System.Text.RegularExpressions
open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Comfy
open RPGGen.Engine.Illustrate
open RPGGen.Engine.Tests.ComfyTests
open RPGGen.Engine.Tests.Snapshot

let openingEvents =
    match Setup.opening Samples.compass with
    | Ok events -> events
    | Error errors -> failwithf "%A" errors

let opened = Evolve.fold Evolve.empty openingEvents
let mira = opened.Characters[CharacterId "mira"]
let bram = opened.Characters[CharacterId "bram"]

let npc (id: string) (name: string) (visual: string) =
    { mira with
        Id = CharacterId id
        Name = name
        Pronouns = None
        Kind = NonPlayer
        Concept = ""
        Visual = visual
        Class = None }

let tam =
    { npc "old-tam" "Old Tam" "a weathered man with skin like cured leather and a heavy woollen shawl" with
        Pronouns = Some Pronouns.He }

let withCharacters (characters: Character list) (world: World) =
    { world with
        Characters =
            characters
            |> List.fold (fun all character -> all |> Map.add character.Id character) world.Characters }

/// The opening world of a sample story.
let openedFrom (spec: Setup.OpeningSpec) =
    match Setup.opening spec with
    | Ok events -> Evolve.fold Evolve.empty events
    | Error errors -> failwithf "%A" errors

let pageOf number events shot : Page =
    { Number = number
      Input = ""
      Actions = []
      Rolls = []
      Round = None
      Defaulted = None
      Requested = []
      Rejected = []
      Repaired = false
      Asides = None
      Counter = None
      ChapterTitle = None
      Chronicle = None
      Plotted = None
      Arced = None
      Interpreted = None
      Cast = None
      Setting = None
      FirstOps = None
      FirstRejected = None
      Events = events
      Beat = ""
      Summary = ""
      Narration = ""
      Shot = shot
      ImagePrompt = None
      Image = None
      Audio = None
      Timings = Map.empty }

let picture references : Picture =
    { Prompt = "a lantern"
      Seed = 42UL
      Width = 1024
      Height = 768
      References = references }

let reference name : Reference =
    { Image = name
      Width = 768
      Height = 1024 }

let find name (graph: Graph) = graph |> List.find (fun node -> node.Name = name)

let input name (node: Node) = node.Inputs |> List.tryFind (fst >> (=) name) |> Option.map snd

/// Every link points at a node earlier in the list (so the graph is complete and acyclic).
let linksResolve (graph: Graph) =
    graph
    |> List.indexed
    |> List.forall (fun (index, node) ->
        node.Inputs
        |> List.forall (fun (_, input) ->
            match input with
            | Link(target, _) -> graph |> List.take index |> List.exists (fun earlier -> earlier.Name = target)
            | _ -> true))

/// A GPU that is always at 18,000 MiB (so every free settles at once).
let idleGpu (_: CancellationToken) = Threading.Tasks.Task.FromResult(Ok 18000)

/// No reading, so the GPU's text encoder is not used: each picture is one prompt with its words in it.
let unreadGpu (_: CancellationToken) = Threading.Tasks.Task.FromResult(Error "no nvidia-smi": Result<int, string>)

/// Readings in turn, the last one for ever.
let gpuReading (first: int list) (last: int) =
    let readings = Collections.Concurrent.ConcurrentQueue first

    fun (_: CancellationToken) ->
        Threading.Tasks.Task.FromResult(
            match readings.TryDequeue() with
            | true, megabytes -> Ok megabytes
            | _ -> Ok last
        )

/// The /prompt bodies a fake ComfyUI saw.
let promptsOf (fake: FakeComfy) = fake.Seen |> List.filter (fun request -> request.Path = "/prompt") |> List.map _.Body

/// A PNG header saying width x height (all pngSize reads), and the end chunk, so it counts as a whole PNG on disk
/// (Store.isWholePng, #240).
let pngHeader (width: int) (height: int) =
    let bigEndian (value: int) = BitConverter.GetBytes value |> Array.rev

    Array.concat
        [ [| 0x89uy; 0x50uy; 0x4Euy; 0x47uy; 0x0Duy; 0x0Auy; 0x1Auy; 0x0Auy |]
          bigEndian 13
          Encoding.ASCII.GetBytes "IHDR"
          bigEndian width
          bigEndian height
          [| 8uy; 2uy; 0uy; 0uy; 0uy |]
          [| 0uy; 0uy; 0uy; 0uy; 0x49uy; 0x45uy; 0x4Euy; 0x44uy; 0xAEuy; 0x42uy; 0x60uy; 0x82uy |] ]

/// A story of its opening page only.
let opening: Store.Story =
    { Header =
        { LogVersion = Store.currentLogVersion
          Id = "s"
          Title = "t"
          Seed = 1UL
          Created = DateTimeOffset.UnixEpoch
          Parent = None
          Style = None
          Difficulty = None
          Follows = None }
      Pages = [ pageOf 0 openingEvents None ] }

/// A ComfyUI that does all it is asked.
let willing (request: Seen) (_: Seen list) =
    match request.Path with
    | "/upload/image" -> 200, utf8 """{"name":"x.png","subfolder":"rpggen","type":"input"}"""
    | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
    | path when path.StartsWith "/history/" -> 200, utf8 (succeeded (path.Substring 9))
    | "/view" -> 200, pngHeader 768 1024
    | "/free" -> 200, [||]
    | _ -> 404, [||]

/// What `work` gives, and its work spans (Telemetry.workSpan) with their tags, in the order they ended.
let private workOf (work: unit -> Threading.Tasks.Task<'result>) =
    task {
        let ended = ConcurrentQueue<Activity>()

        use listener =
            new ActivityListener(
                ShouldListenTo = (fun source -> source.Name = Telemetry.workSourceName),
                Sample = SampleActivity<ActivityContext>(fun _ -> ActivitySamplingResult.AllDataAndRecorded),
                ActivityStopped = Action<Activity> ended.Enqueue
            )

        ActivitySource.AddActivityListener listener
        // Other tests run beside this one: only the spans of this trace.
        use asking = (new Activity("asking")).Start()
        let! result = work ()

        return
            result,
            [ for span in ended do
                  if span.TraceId = asking.TraceId then
                      span.OperationName, [ for tag in span.TagObjects -> string tag.Value ] ]
    }

[<Tests>]
let tests =
    testList
        "illustrate"
        [ test "portrait graph: FLUX.3 text-to-image, the exact API JSON" {
              let graph =
                  graph
                      None
                      { picture [] with
                          Width = 768
                          Height = 1024 }

              Expect.equal
                  (toApi graph)
                  """{"1":{"class_type":"UNETLoader","inputs":{"unet_name":"flux3-image-klein-int8-convrot.safetensors","weight_dtype":"default"}},"2":{"class_type":"VAELoader","inputs":{"vae_name":"flux2-vae.safetensors"}},"3":{"class_type":"CLIPLoader","inputs":{"clip_name":"qwen3vl_4b_int8_convrot.safetensors","type":"flux3","device":"cpu"}},"4":{"class_type":"CLIPTextEncode","inputs":{"clip":["3",0],"text":"a lantern"}},"5":{"class_type":"ConditioningZeroOut","inputs":{"conditioning":["4",0]}},"6":{"class_type":"EmptyFlux2LatentImage","inputs":{"width":768,"height":1024,"batch_size":1}},"7":{"class_type":"KSampler","inputs":{"model":["1",0],"positive":["4",0],"negative":["5",0],"latent_image":["6",0],"seed":42,"steps":16,"cfg":1,"sampler_name":"euler","scheduler":"simple","denoise":1}},"8":{"class_type":"VAEDecode","inputs":{"samples":["7",0],"vae":["2",0]}},"9":{"class_type":"SaveImage","inputs":{"images":["8",0],"filename_prefix":"rpggen"}}}"""
                  "snapshot"
          }

          test "page graph with two references: each cropped to its top half, then ReferenceMultiLatent" {
              let graph = graph None (picture [ reference "rpggen/s-mira.png"; reference "rpggen/s-bram.png" ])
              Expect.isTrue (linksResolve graph) "every link resolves to an earlier node"

              for index, image in [ 0, "rpggen/s-mira.png"; 1, "rpggen/s-bram.png" ] do
                  Expect.equal (find $"reference-{index}" graph |> input "image") (Some(Text image)) "loaded"
                  let crop = find $"reference-{index}-top" graph
                  Expect.equal crop.Class "ImageCrop" "cropped in the graph"

                  Expect.equal
                      crop.Inputs
                      [ "image", link $"reference-{index}"
                        "width", Whole 768L
                        "height", Whole 512L
                        "x", Whole 0L
                        "y", Whole 0L ]
                      "top 50% of a 768x1024 portrait"

              let references = find "references" graph
              Expect.equal references.Class "ReferenceMultiLatent" "multi-reference"

              Expect.equal
                  (input "images.image0" references)
                  (Some(link "reference-0-top"))
                  "slot 0 = first cast member"

              Expect.equal (input "images.image1" references) (Some(link "reference-1-top")) "slot 1"
              Expect.equal (input "images.image2" references) None "no third slot"
              Expect.equal (input "resolution" references) (Some(Text "resize")) "resize"
              Expect.equal (input "resolution.megapixels" references) (Some(Number 0.5)) "0.5 MP"
              Expect.equal (input "vae" references) (Some(link "vae")) "vae"

              let sampler = find "sampler" graph
              Expect.equal (input "positive" sampler) (Some(Link("references", 0))) "positive from output 0"
              Expect.equal (input "negative" sampler) (Some(Link("references", 1))) "negative from output 1"
              Expect.equal (input "steps" sampler) (Some(Whole 16L)) "16 steps"
              Expect.equal (input "seed" sampler) (Some(Seed 42UL)) "seed"
              Expect.equal (find "latent" graph |> input "width") (Some(Whole 1024L)) "landscape page"
              Expect.equal (find "text-encoder" graph |> input "device") (Some(Text "cpu")) "text encoder on the CPU"

              let json = toApi graph
              Expect.stringContains json "\"images.image1\":[\"" "dotted input names kept"
          }

          test "four references fill four slots" {
              let graph = graph None (picture ([ 1..4 ] |> List.map (fun index -> reference $"r{index}.png")))
              let references = find "references" graph
              let slots = references.Inputs |> List.map fst |> List.filter (fun name -> name.StartsWith "images.")
              Expect.equal slots [ "images.image0"; "images.image1"; "images.image2"; "images.image3" ] "slots"
              Expect.isTrue (linksResolve graph) "links"
          }

          test "words read before: the picture's graph loads them from their file and names no text encoder (#34)" {
              let graph = graph (Some "abc_00001_.safetensors") (picture [ reference "r.png" ])
              Expect.isTrue (linksResolve graph) "links"

              Expect.equal
                  (find "prompt" graph |> input "conditioning_name")
                  (Some(Text "abc_00001_.safetensors"))
                  "the words' file"

              Expect.isFalse ((toApi graph).Contains textEncoderModel) "no text encoder to load beside FLUX.3"
          }

          test "words graph: one text encoder on the GPU, a file for each prompt (#34)" {
              let graph = wordsGraph [ "a1", "a lantern"; "b2", "a boat" ]
              Expect.isTrue (linksResolve graph) "links"

              Expect.equal
                  (toApi graph)
                  "{\"1\":{\"class_type\":\"CLIPLoader\",\"inputs\":{\"clip_name\":\"qwen3vl_4b_int8_convrot.safetensors\",\"type\":\"flux3\",\"device\":\"default\"}},\"2\":{\"class_type\":\"CLIPTextEncode\",\"inputs\":{\"clip\":[\"1\",0],\"text\":\"a lantern\"}},\"3\":{\"class_type\":\"SaveConditioning\",\"inputs\":{\"conditioning\":[\"2\",0],\"filename_prefix\":\"words/a1\"}},\"4\":{\"class_type\":\"CLIPTextEncode\",\"inputs\":{\"clip\":[\"1\",0],\"text\":\"a boat\"}},\"5\":{\"class_type\":\"SaveConditioning\",\"inputs\":{\"conditioning\":[\"4\",0],\"filename_prefix\":\"words/b2\"}}}"
                  "snapshot"
          }

          test "seeds are fixed per story and page (pinned), and differ between pages and portraits" {
              Expect.equal
                  (pageSeed "20261208-223319-smoke" 3)
                  4723639168345497UL
                  "pinned: same on every run and machine"

              Expect.equal (pageSeed "s" 1) (pageSeed "s" 1) "deterministic"
              Expect.notEqual (pageSeed "s" 1) (pageSeed "s" 2) "page"
              Expect.notEqual (pageSeed "s" 1) (pageSeed "t" 1) "story"
              Expect.notEqual (portraitSeed "s" (CharacterId "1")) (pageSeed "s" 1) "portrait vs page"
              Expect.isLessThan (pageSeed "s" 1) (1UL <<< 53) "fits a JSON number exactly"
          }

          test "portrait prompt: the character's visual, the style, no text" {
              let prompt = portraitPrompt engraving mira

              Expect.stringStarts
                  prompt
                  "Full-length character portrait, standing, plain parchment background, facing the viewer. Mira, a woman, a halfling. "
                  "framing, then who she is (#112)"

              Expect.stringContains prompt (mira.Visual.Substring 1) "visual verbatim, after its capital"
              Expect.stringContains prompt $"Style: {engraving}." "style"
              Expect.stringEnds prompt "No text, no lettering, no signature." "no text"
          }

          test "page prompt: shot, place, mood, staging, cited references in cast order, visuals, style" {
              let shot =
                  { Shot = "Mira leans toward Old Tam on the pier, Bram behind her"
                    Mood = "Somber" }

              let place = World.tryLocation opened.PartyLocation opened
              let prompt = pagePrompt engraving shot (settingOf opened shot None) [ mira; tam; bram ]
              Expect.stringStarts prompt "Mira leans toward Old Tam on the pier, Bram behind her." "shot first"
              Expect.stringContains prompt $"The place: {place.Value.Visual}." "place visual"
              Expect.stringContains prompt "Mood: Somber." "mood"
              Expect.stringContains prompt (staging [ mira; tam; bram ]) "staging line"
              Expect.stringContains (staging [ mira; tam ]) "Every face" "where faces turn"
              Expect.stringContains (staging [ mira ]) "Mira is drawn once" "nobody beside one who is alone"
              Expect.isFalse ((staging []).Contains "face") "a place has no face"

              Expect.stringContains
                  prompt
                  "Mira is the person in <ref_image_0>; Old Tam is the person in <ref_image_1>; Bram is the person in <ref_image_2>; keep their faces, hair, clothes and equipment."
                  "references cited in cast order"

              for character, lead in [ mira, "a woman, a halfling"; tam, "a man"; bram, "a man" ] do
                  Expect.stringContains prompt $"{character.Name}: {lead}. " "who they are first (#112)"
                  Expect.stringContains prompt (character.Visual.Substring 1) "visual pasted verbatim"

              Expect.stringEnds prompt $"Style: {engraving}. No text, no lettering, no signature." "style, no text"
              Expect.isFalse (prompt.Contains "ref_image_3") "no fourth reference"
          }

          test "page prompt with nobody present cites no reference" {
              let prompt = pagePrompt engraving { Shot = "An empty beach"; Mood = "" } [] []
              Expect.isFalse (prompt.Contains "<ref_image") "no references"
              Expect.isFalse (prompt.Contains "Mood:") "no empty mood"
          }

          test "cover prompt: the tale, the first place, the party cited in order, the style, never lettered (#38)" {
              let place = World.tryLocation opened.PartyLocation opened
              let prompt = coverPrompt engraving "The Silver Compass" place [ mira; bram ]

              Expect.stringStarts
                  prompt
                  "The front cover illustration of an old storybook, the tale of The Silver Compass."
                  "the tale first"

              Expect.stringContains prompt $"The place: {place.Value.Name}, {place.Value.Visual}" "the place"

              Expect.stringContains
                  prompt
                  "Mira is the person in <ref_image_0>; Bram is the person in <ref_image_1>; keep their faces, hair, clothes and equipment."
                  "references cited in party order"

              Expect.stringEnds prompt $"Style: {engraving}. No text, no lettering, no signature." "style, no text"
              Expect.isFalse ((coverPrompt engraving "Empty" None []).Contains "<ref_image") "no party, no references"
          }

          test "lead: the pronouns' noun (#311), then the people, from the visual, else the concept (#112)" {
              let leadAs pronouns visual concept =
                  lead
                      { tam with
                          Pronouns = pronouns
                          Visual = visual
                          Concept = concept }

              let she, he, they, it = Some Pronouns.She, Some Pronouns.He, Some Pronouns.They, Some Pronouns.It
              let leadOf = leadAs None
              Expect.equal (leadAs they "a slender person, an elf" "") (Some "a person, an elf") "they"

              // Nothing records a band or a creature: no noun without a word for one person, or a class.
              Expect.isNone (leadAs they "A band of goblins" "") "a band"
              Expect.equal (leadAs he "A vast red dragon" "") (Some "male") "a dragon"
              Expect.equal (leadAs she "A grey she-wolf" "") (Some "female") "a wolf"

              Expect.equal
                  (lead
                      { tam with
                          Pronouns = they
                          Class = Some "rogue"
                          Visual = "cropped hair, a grey cloak" })
                  (Some "a person")
                  "a hero is one person, whatever the look says"

              Expect.equal
                  (leadAs she "a tired woman in grey, a child on her hip" "")
                  (Some "a woman")
                  "the first word that says who"

              Expect.equal (leadAs they "a tall man in grey" "") (Some "a person") "the field, not a word of the look"
              Expect.equal (leadAs it "a suit of rusted armour" "") None "it: the look says what it is"
              Expect.equal (leadAs None "a weathered woman" "") (Some "a woman") "a log before #311: the look's word"

              Expect.equal
                  (leadAs None "stocky dwarf woman with braided auburn beard-locks" "a dwarf paladin")
                  (Some "a woman, a dwarf")
                  "Hilde in an older story (#112)"

              Expect.equal (leadAs they "a freckled child in grey" "") (Some "a child") "a child"

              Expect.equal
                  (leadAs she "stocky dwarf woman with braided auburn beard-locks" "a dwarf paladin")
                  (Some "a woman, a dwarf")
                  "Hilde"

              Expect.equal
                  (leadAs he "wiry young man, a longbow" "a cheerful human ranger")
                  (Some "a man")
                  "human is left out"

              Expect.equal (leadOf "slender elf with long hair" "an elf wizard") (Some "an elf") "no pronouns"

              Expect.equal
                  (leadAs she "a girl of twelve in grey" "a half-elf bard")
                  (Some "a girl, a half-elf")
                  "the people from the concept"

              Expect.equal (leadOf "A lean wolf with matted grey fur." "wolf") None "a beast"

              // Words about things and other people (10 Dec review).
              Expect.equal
                  (leadAs she "tall woman with a dwarven warhammer" "a human sellsword")
                  (Some "a woman")
                  "a dwarven thing is not a dwarf"

              Expect.equal (leadAs he "lean man in an elven cloak" "") (Some "a man") "nor an elven one"
              Expect.equal (leadAs she "a dwarven woman in mail" "") (Some "a woman, a dwarf") "a dwarven woman is"
              Expect.equal (leadOf "stocky, with braids" "a dwarven cleric") (Some "a dwarf") "a concept says who"
              Expect.equal (leadOf "lean, in green" "elven ranger") (Some "an elf") "without an article"
              Expect.equal (leadOf "lean, in green" "a grim elven ranger") (Some "an elf") "after one more word"
              Expect.equal (leadOf "soot-stained" "a smith with a dwarven hammer") None "not about the smith"
              Expect.equal (leadOf "a hooded shape with a dead woman's ring" "") None "someone else's ring"
              Expect.equal (leadOf "a goblin-hide cloak and an orc’s tusk" "") None "made of one, or one's"

              let cloaked =
                  Portraits.drawn
                      { Page = 3
                        Text =
                          "stocky, braided auburn hair. Now: the man at the gate's cloak is over her, a man no more." }
                      { tam with
                          Pronouns = she
                          Concept = "a dwarf woman" }

              Expect.equal (lead cloaked) (Some "a woman, a dwarf") "nothing is read from the update"

              Expect.equal (leadOf "a human shape, a manticore tail" "") None "whole words only"

              let updated =
                  Portraits.drawn
                      { Page = 3
                        Text = "stocky dwarf woman with braided beard-locks. Now: a scar across her cheek." }
                      { tam with Pronouns = she }

              Expect.stringContains
                  (portraitPrompt engraving updated)
                  "Old Tam, a woman, a dwarf. Stocky dwarf woman with braided beard-locks. Now: a scar across her cheek."
                  "an updated look keeps its lead"

              let shadow =
                  { tam with
                      Pronouns = None
                      Visual = "a hunched silhouette"
                      Concept = "a hulking shape" }

              Expect.equal
                  (portraitPrompt engraving shadow)
                  $"Full-length character portrait, standing, plain parchment background, facing the viewer. Old Tam, a hunched silhouette. Style: {engraving}. {noText}"
                  "no lead: the prompt is as before"
          }

          test "a structured look (#258): who leads the picture, and what they wear never says who they are" {
              let draft: PersonLook.Draft =
                  { Who = PersonLook.Who.Adult
                    People = PersonLook.People.Human
                    Kind = "none"
                    Age = PersonLook.Age.Old
                    Build = PersonLook.Build.Slight
                    Hair = "white hair"
                    Clothes = "an elven cloak, a dead woman's boots"
                    Mark = PersonLook.Mark.NoMark }

              let drawnAs pronouns draft =
                  { npc "stranger" "Stranger" (Expect.wantOk (PersonLook.text pronouns draft) "a look") with
                      Pronouns = pronouns }

              let drawn = drawnAs (Some Pronouns.He)
              let they, it = Some Pronouns.They, Some Pronouns.It

              let tabaxi =
                  { draft with
                      People = PersonLook.People.Other
                      Kind = "tabaxi" }

              let wolf =
                  { tabaxi with
                      Who = PersonLook.Who.Creature
                      Kind = "grey wolf"
                      Hair = "none"
                      Clothes = "none" }

              Expect.equal (lead (drawn draft)) (Some "a man") "an elven cloak is no elf, a woman's boots no woman"

              Expect.equal
                  (lead (
                      drawn
                          { draft with
                              People = PersonLook.People.Dwarf }
                  ))
                  (Some "a man, a dwarf")
                  "his people beside him, whatever the cloak"

              Expect.equal (lead (drawnAs they tabaxi)) (Some "a person") "they, and a people the lead has no word for"
              Expect.isNone (lead (drawnAs it wolf)) "no person"

              Expect.stringContains
                  (portraitPrompt engraving (drawn draft))
                  "Stranger, a man. An old man, slight, white hair, an elven cloak, a dead woman's boots. Style:"
                  "his portrait"

              Expect.stringContains
                  (portraitPrompt engraving (drawnAs they tabaxi))
                  "Stranger, a person. An old tabaxi person, slight,"
                  "a tabaxi, not a human"

              Expect.stringContains
                  (portraitPrompt engraving (drawnAs it wolf))
                  "Stranger, A grey wolf, slight. Style:"
                  "a wolf, not a creature"
          }

          test "prompt text is pinned: every sample's party, three NPCs, a page and a cover (#112)" {
              let greyhollow = openedFrom Samples.greyhollow
              let bell = openedFrom Samples.drownedBell
              let party (world: World) = world.Party |> List.map (fun id -> world.Characters[id])

              let wolf =
                  npc "grey-wolf" "Grey Wolf" "A lean, hungry-looking wolf with matted grey fur."
                  |> fun wolf -> { wolf with Concept = "wolf" }

              let shadow =
                  npc
                      "cave-dweller"
                      "Cave Dweller"
                      "A massive, hunched silhouette with glowing eyes peering from the cave mouth"

              for character in party opened @ party greyhollow @ party bell @ [ tam; wolf; shadow ] do
                  let (CharacterId id) = character.Id
                  snapshot $"prompt-portrait-{id}.txt" (portraitPrompt engraving character)

              let shot =
                  { Shot =
                      "Hilde kneels in the dim torchlight, examining a rusted helmet among white bones, while Pip watches."
                    Mood = "Somber" }

              let place = World.tryLocation greyhollow.PartyLocation greyhollow

              snapshot
                  "prompt-page-greyhollow.txt"
                  (pagePrompt engraving shot (settingOf greyhollow shot None) (party greyhollow))

              snapshot "prompt-cover-greyhollow.txt" (coverPrompt engraving "Under Greyhollow" place (party greyhollow))
          }

          test "cover cast: the standing party in sheet order, at most four (#38)" {
              let party = coverCast opened |> List.map _.Id
              Expect.equal party (opened.Party |> List.truncate maxCast) "the party as on the sheet"
              Expect.equal (coverSeed "a") (coverSeed "a") "the cover's seed is fixed by the story"
              Expect.notEqual (coverSeed "a") (pageSeed "a" 0) "and is not page 0's"
          }

          test "style: the story's own wins, engraving when it has none" {
              Expect.equal (styleOf { opened.Bible with ArtStyle = "" }) engraving "default"

              Expect.equal
                  (styleOf
                      { opened.Bible with
                          ArtStyle = " watercolour " })
                  "watercolour"
                  "the story's"
          }

          test "style presets: fixed keys, engraving first and unchanged; the header's preset wins over the bible (#10)" {
              Expect.equal
                  (styles |> List.map _.Key)
                  [ "engraving"; "watercolour"; "gouache"; "ink-and-wash"; "illuminated" ]
                  "keys"

              Expect.equal defaultStyle.Prompt engraving "the default is the Phase 0 engraving, word for word"

              Expect.equal
                  (styles |> List.map _.Prompt |> List.distinct |> List.length)
                  styles.Length
                  "distinct prompts"

              for preset in styles do
                  Expect.isFalse
                      (RegularExpressions.Regex.IsMatch(preset.Prompt, @"\b(text|letter\w*|words?|script)\b"))
                      $"{preset.Key} asks for no lettering"

              let bible =
                  { opened.Bible with
                      ArtStyle = "the bible's own" }

              let watercolour = (tryStyle "watercolour").Value
              Expect.equal (styleFor (Some "watercolour") bible) watercolour.Prompt "the header's preset"
              Expect.equal (styleFor None bible) "the bible's own" "an old story: its bible"
              Expect.equal (styleFor (Some "gone") bible) "the bible's own" "an unknown key: its bible"
              Expect.equal (styleFor None { bible with ArtStyle = "" }) engraving "neither: engraving"
          }

          test "cast: named people present first, then the standing party, never more than four" {
              let elsewhere =
                  { npc "hermit" "The Hermit" "a hermit" with
                      Location = LocationId "somewhere-else" }

              let guard = npc "guard" "Customs Guard" "a guard"
              let world = opened |> withCharacters [ tam; elsewhere; guard ]
              let castOf shot = cast world shot None |> List.map _.Name

              Expect.equal
                  (castOf "Old Tam waves at Bram and the others")
                  [ "Bram"; "Old Tam"; "Mira" ]
                  "named (party in sheet order first), then the unnamed party"

              Expect.equal (castOf "A wide shot of the beach") [ "Mira"; "Bram" ] "the party when nobody is named"
              Expect.equal (castOf "The Hermit shouts at Mira") [ "Mira" ] "someone elsewhere is not drawn"

              let many =
                  opened
                  |> withCharacters (
                      [ 1..4 ] |> List.map (fun index -> npc $"sailor-{index}" $"Sailor{index}" "a sailor")
                  )

              let crowd = cast many "Sailor1, Sailor2, Sailor3 and Sailor4 haul on the rope beside Mira and Bram" None
              Expect.equal crowd.Length maxCast "capped at four"
              Expect.equal (crowd |> List.take 2 |> List.map _.Name) [ "Mira"; "Bram" ] "party first among the named"
          }

          test "cast: someone hidden is never drawn, asked about or named in the prompt (#238)" {
              let lurker =
                  { npc "lurker" "Sable Quill" "a figure in a soot-black cloak" with
                      Tags = set [ "hidden" ] }

              let sneaking = { bram with Tags = set [ "hidden" ] }
              let world = opened |> withCharacters [ tam; lurker; sneaking ]
              let shot = "Sable Quill watches Old Tam, Mira and Bram from the dark"
              Expect.equal (outsideParty world |> List.map _.Name) [ "Old Tam" ] "only the people the players can see"
              Expect.isEmpty (namedOutside world shot |> List.filter ((=) lurker.Id)) "not by the name match"

              let asked = Collections.Concurrent.ConcurrentQueue<string>()

              let odds =
                  fun _ (question: string list -> string) _ ->
                      asked.Enqueue(question [ "YES"; "NO" ])
                      let yes = Some(Map [ "YES", 1.0; "NO", 0.0 ])
                      Threading.Tasks.Task.FromResult [ yes; yes ]

              let chosen, _ =
                  (SideQuestions.castChoice odds world shot CancellationToken.None).GetAwaiter().GetResult()

              // Each question holds the shot; only the people asked about bring their looks.
              Expect.isNonEmpty asked "Old Tam is asked about"
              Expect.isFalse (asked |> Seq.exists (fun question -> question.Contains "soot-black")) "never asked about"
              let drawn = cast world shot chosen
              Expect.isFalse (drawn |> List.exists (fun character -> character.Id = lurker.Id)) "not drawn"
              Expect.isTrue (drawn |> List.exists (fun character -> character.Id = bram.Id)) "a hiding member is drawn"
              let prompt = pagePrompt "engraving" { Shot = shot; Mood = "" } [] drawn
              Expect.isFalse (prompt.Contains "soot-black") "their looks are not in the prompt"
          }

          test "cast counts: people asked, tiebreaks asked, and tiebreaks that overturned the name match (#259)" {
              let world = opened |> withCharacters [ tam ]
              let shot = "A wide shot of the beach"
              let yes = Some(Map [ "YES", 1.0; "NO", 0.0 ])
              let no = Some(Map [ "YES", 0.0; "NO", 1.0 ])

              // The cast question puts Old Tam in the picture though the shot does not name him: the tiebreak decides.
              let counted (tiebreak: Map<string, float> option) =
                  let odds =
                      fun (rule: string) _ _ ->
                          let answer = if rule = QuestionPrompts.castTiebreakRule then tiebreak else yes
                          Threading.Tasks.Task.FromResult [ answer; answer ]

                  let chosen, _, counts =
                      (SideQuestions.castChoiceCounted odds world shot CancellationToken.None).GetAwaiter().GetResult()

                  chosen, counts

              let kept, overturned = counted yes
              Expect.equal kept (Some [ tam.Id ]) "the tiebreak draws him"

              Expect.equal
                  overturned
                  { Asked = 1
                    Tiebreaks = 1
                    Overturned = 1 }
                  "against the name match"

              let left, sided = counted no
              Expect.equal left (Some []) "the tiebreak leaves him out"

              Expect.equal
                  sided
                  { Asked = 1
                    Tiebreaks = 1
                    Overturned = 0 }
                  "with the name match"

              // A tiebreak with no odds keeps the question's answer: that overturns nothing it said (#259 review).
              let unanswered, silent = counted None
              Expect.equal unanswered (Some [ tam.Id ]) "the question's answer stands"

              Expect.equal
                  silent
                  { Asked = 1
                    Tiebreaks = 1
                    Overturned = 0 }
                  "no answer, no overturn"
          }

          test "cast: a common word of a name does not name the person (#153)" {
              let guard = npc "guard" "Customs Guard" "a guard"
              let world = opened |> withCharacters [ tam; guard ]
              let castOf shot = cast world shot None |> List.map _.Name

              Expect.equal
                  (castOf "Mira and Bram row past an old jetty")
                  [ "Mira"; "Bram" ]
                  "an old jetty is not Old Tam"

              Expect.equal (castOf "Old Tam waves from the jetty") [ "Old Tam"; "Mira"; "Bram" ] "his name"
              Expect.equal (castOf "Tam waves from the jetty") [ "Old Tam"; "Mira"; "Bram" ] "his last name word"

              Expect.equal
                  (castOf "The guards shout from the quay")
                  [ "Customs Guard"; "Mira"; "Bram" ]
                  "a plural of the noun"

              Expect.equal (castOf "A customs man waves") [ "Mira"; "Bram" ] "a lower-case modifier is not the person"
          }

          test "cast: a fallen party member is drawn only when the shot names them" {
              let world = opened |> withCharacters [ { bram with Life = Down } ]

              Expect.equal
                  (cast world "Mira looks out to sea" None |> List.map _.Name)
                  [ "Mira" ]
                  "unnamed and down: left out"

              Expect.equal
                  (cast world "Mira kneels over Bram" None |> List.map _.Name)
                  [ "Mira"; "Bram" ]
                  "named: drawn"
          }

          test "cast with the question's answer (#183): the standing party, then the chosen; names in the shot ignored" {
              let guard = npc "guard" "Customs Guard" "a guard"
              let world = opened |> withCharacters [ tam; guard ]
              let castOf shot chosen = cast world shot (Some chosen) |> List.map _.Name

              Expect.equal (castOf "Mira and Bram row past an old jetty" []) [ "Mira"; "Bram" ] "nobody chosen"

              Expect.equal
                  (castOf "A burly man bars the way" [ CharacterId "guard" ])
                  [ "Mira"; "Bram"; "Customs Guard" ]
                  "described, not named, and chosen"

              Expect.equal
                  (castOf "Old Tam waves at Mira and Bram" [ CharacterId "guard" ])
                  [ "Mira"; "Bram"; "Customs Guard" ]
                  "a stranger's name in the shot is not read"

              Expect.equal
                  (castOf "A wide shot" [ CharacterId "hermit"; CharacterId "mira" ])
                  [ "Mira"; "Bram" ]
                  "an id not present outside the party is ignored"

              let down = opened |> withCharacters [ { bram with Life = Down } ]

              Expect.equal
                  (cast down "Mira kneels" (Some [ CharacterId "bram" ]) |> List.map _.Name)
                  [ "Mira"; "Bram" ]
                  "a fallen member chosen"

              Expect.equal
                  (cast down "Mira kneels over Bram" (Some []) |> List.map _.Name)
                  [ "Mira" ]
                  "a fallen member not chosen"

              let many =
                  opened
                  |> withCharacters (
                      [ 1..4 ] |> List.map (fun index -> npc $"sailor-{index}" $"Sailor{index}" "a sailor")
                  )

              let all = [ 1..4 ] |> List.map (fun index -> CharacterId $"sailor-{index}")
              let crowd = cast many "Sailors haul" (Some all)
              Expect.equal crowd.Length maxCast "capped at four"

              Expect.equal
                  (crowd |> List.map _.Name)
                  [ "Mira"; "Bram"; "Sailor1"; "Sailor2" ]
                  "the party first; the chosen fill the places left"

              let fullParty =
                  { opened with
                      Party = opened.Party @ [ CharacterId "pip"; CharacterId "hilde" ] }
                  |> withCharacters
                      [ { npc "pip" "Pip" "a halfling" with
                            Kind = PlayerCharacter }
                        { npc "hilde" "Hilde" "a dwarf" with
                            Kind = PlayerCharacter }
                        guard ]

              Expect.equal
                  (cast fullParty "A burly man bars the way" (Some [ CharacterId "guard" ]) |> List.map _.Name)
                  [ "Mira"; "Bram"; "Pip"; "Customs Guard" ]
                  "a party of four keeps one place for the chosen"

              Expect.equal
                  (cast fullParty "A wide shot" (Some []) |> List.map _.Name)
                  [ "Mira"; "Bram"; "Pip"; "Hilde" ]
                  "nobody chosen: the whole party"

              // A companion makes five (#224): the one the shot is about is never the one left out (#324).
              let five =
                  { fullParty with
                      Party = fullParty.Party @ [ CharacterId "ferryman" ] }
                  |> withCharacters [ npc "ferryman" "Corwin Ash" "a bent old ferryman" ]

              let drawn shot chosen = cast five shot (Some chosen) |> List.map _.Name

              Expect.equal
                  (drawn "Corwin wrestles the rudder beside the others" [])
                  [ "Mira"; "Bram"; "Pip"; "Corwin Ash" ]
                  "the fifth, in sheet order"

              Expect.equal
                  (drawn "Corwin and Hilde face a burly man with the others" [ CharacterId "guard" ])
                  [ "Mira"; "Hilde"; "Corwin Ash"; "Customs Guard" ]
                  "and beside one chosen"
          }

          test "a hero the shot leaves out is not drawn (#375)" {
              let guard = npc "guard" "Customs Guard" "a guard"
              let world = opened |> withCharacters [ guard ]
              let drawn shot chosen = cast world shot chosen |> List.map _.Name

              for chosen in [ Some []; None ] do
                  Expect.equal (drawn "Mira kneels at the water's edge" chosen) [ "Mira" ] "only the one it names"
                  Expect.equal (drawn "Rain falls on the pier" chosen) [ "Mira"; "Bram" ] "it names nobody: all"

                  Expect.equal
                      (drawn "Seen from behind the party, Mira points at the cave" chosen)
                      [ "Mira"; "Bram" ]
                      "the whole party is in it"

              let ash = opened |> withCharacters [ { bram with Name = "Bram Ash" } ]
              let drift = cast ash "A drift of ash on the pier" (Some []) |> List.map _.Name
              Expect.equal drift [ "Mira"; "Bram Ash" ] "a common word names no hero"

              Expect.equal
                  (drawn "Mira leans over the counter; a clerk frowns" (Some [ guard.Id ]))
                  [ "Mira"; "Customs Guard" ]
                  "nobody to stand in for the stranger"

              Expect.equal
                  (drawn "The guard bars the way" (Some [ guard.Id ]))
                  [ "Mira"; "Bram"; "Customs Guard" ]
                  "a shot of the stranger alone keeps the heroes"
          }

          test "setting: the look when it fits the shot, the weather and the light outdoors only (#373, #374)" {
              let world =
                  { opened with
                      Clock = GameTime(18 * 60)
                      Weather = "cold rain off the sea" }

              let place = (World.tryLocation world.PartyLocation world).Value

              let shot words = { Shot = words; Mood = "" }

              let setting words underSky lookFits =
                  settingOf
                      world
                      (shot words)
                      (Some
                          { UnderSky = underSky
                            LookFits = lookFits })

              let look = $"The place: {place.Visual}."
              let weather = "The weather: cold rain off the sea."
              Expect.equal (settingOf world (shot "Mira runs") None) [ look ] "no answer: the look alone"
              Expect.equal (setting "Mira runs" true true) [ look; "Outdoors, at dusk."; weather ] "outdoors"
              Expect.equal (setting "Mira runs" true false) [ "Outdoors, at dusk."; weather ] "not a room's look"

              Expect.equal
                  (setting "Mira at dawn" true true)
                  [ look; "Outdoors."; weather ]
                  "the shot has its own light"

              Expect.equal (setting "Mira runs" false true) [ look ] "indoors: no weather"

              Expect.equal
                  (setting "Mira runs" false false)
                  [ "Indoors, with a roof or rock overhead." ]
                  "a building's outside is left out of a shot inside it"
          }

          test "setting questions: both answered or none, and a place without a look is not asked about" {
              let ask (world: World) answer =
                  let odds _ (question: string list -> string) _ =
                      Threading.Tasks.Task.FromResult(answer (question [ "YES"; "NO" ]))

                  (SideQuestions.askSetting odds world "Mira on the shore" CancellationToken.None)
                      .GetAwaiter()
                      .GetResult()

              let yes = Some(Map [ "YES", 0.9; "NO", 0.1 ])
              let no = Some(Map [ "YES", 0.2; "NO", 0.8 ])
              let ofLook (question: string) = question.StartsWith "A place in the book"

              Expect.equal
                  (ask opened (fun question -> if ofLook question then [ no; no ] else [ yes; yes ]))
                  (Some { UnderSky = true; LookFits = false })
                  "each its own answer"

              Expect.isNone
                  (ask opened (fun question -> if ofLook question then [ yes; None ] else [ yes; yes ]))
                  "one short"

              Expect.isNone (ask opened (fun _ -> [ yes; no ])) "the two orders disagree"

              let bare =
                  { opened with
                      Locations = opened.Locations |> Map.map (fun _ place -> { place with Visual = "" }) }

              Expect.equal
                  (ask bare (fun question -> if ofLook question then [ None ] else [ no; no ]))
                  (Some { UnderSky = false; LookFits = true })
                  "nothing to disagree"
          }

          test "a page's cast answer survives the page log and reaches the picture's cast (#183)" {
              let guard = npc "guard" "Customs Guard" "a guard"
              let world = opened |> withCharacters [ guard ]

              let page =
                  { pageOf 1 [] None with
                      Cast = Some [ CharacterId "guard" ] }

              let line = Json.serialize page
              let back = Json.deserialize<Page> line |> Result.defaultWith failwith
              Expect.equal back.Cast page.Cast "Cast round-trips"

              Expect.equal
                  (cast world "A burly man bars the way" back.Cast |> List.map _.Name)
                  [ "Mira"; "Bram"; "Customs Guard" ]
                  "the stored answer casts the guard"

              let old = Json.deserialize<Page>(Json.serialize (pageOf 1 [] None))
              Expect.equal (old |> Result.map _.Cast) (Ok None) "a page without it reads None"
              Expect.isFalse ((Json.serialize (pageOf 1 [] None)).Contains "\"Cast\"") "None is not written"
          }

          test "the cast question's answer from odds (#183): mean YES share over the orders, None when any is missing" {
              let odds yes no = Some(Map [ "YES", yes; "NO", no ])
              let guard, tamId = CharacterId "guard", CharacterId "tam"

              Expect.equal
                  (chosenFrom [ guard, [ odds 0.9 0.1; odds 0.3 0.7 ]; tamId, [ odds 0.1 0.9; odds 0.2 0.8 ] ])
                  (Some [ guard ])
                  "the guard's mean is 0.6, Tam's 0.15"

              Expect.equal (chosenFrom []) (Some []) "nobody to ask"
              Expect.equal (chosenFrom [ guard, [ odds 0.9 0.1; None ] ]) None "an order with no odds"
              Expect.equal (chosenFrom [ guard, [ odds 0.2 0.1; odds 0.9 0.1 ] ]) None "YES and NO under half the mass"
          }

          test "opening page: no shot, so the party arrives at the start" {
              let shot = shotOf (pageOf 0 openingEvents None) opened
              Expect.equal shot.Shot "A wide shot: Mira and Bram arrive at Cliff Foot." "establishing shot"
          }

          test "the world for a page is the fold of the pages up to it" {
              let pages =
                  [ pageOf 0 openingEvents None
                    pageOf
                        1
                        [ CharacterCreated
                              { tam with
                                  Location = opened.PartyLocation } ]
                        None
                    pageOf 2 [ LifeChanged(tam.Id, Dead) ] None ]

              Expect.isNone (worldAt pages 0 |> World.tryCharacter tam.Id) "not yet met"

              Expect.equal
                  (worldAt pages 1 |> World.tryCharacter tam.Id |> Option.map _.Life)
                  (Some Alive)
                  "alive on page 1"

              Expect.equal
                  (worldAt pages 2 |> World.tryCharacter tam.Id |> Option.map _.Life)
                  (Some Dead)
                  "dead on page 2"
          }

          test "a picture never reads the secret role of someone the arc made (#258)" {
              let made id name visual role =
                  CharacterCreated
                      { npc id name visual with
                          Pronouns = (if id = "spy" then Some Pronouns.He else None)
                          Concept = role
                          Location = opened.PartyLocation }

              let pages =
                  [ { pageOf 0 openingEvents None with
                        Arced =
                            Some
                                [ made
                                      "knight"
                                      "The Hollow Knight"
                                      "The Hollow Knight"
                                      "the armour of a man, once a dwarf"
                                  made "moss-man" "The Moss-Man" "The Moss-Man" "a bog spirit"
                                  made "spy" "Pell" "An old man, slight, white hair, a grey coat." "a goblin spy" ] }
                    pageOf 1 [ made "guest" "Guest" "tall, in grey" "a dwarf cook" ] None ]

              let drawn id =
                  let _, look = (Portraits.at pages 1)[CharacterId id]
                  Portraits.drawn look (worldAt pages 1).Characters[CharacterId id]

              Expect.isNone (lead (drawn "knight")) "nobody knows whose armour it was"
              Expect.isNone (lead (drawn "moss-man")) "a look that is only a name says no more than the name"
              Expect.equal (lead (drawn "spy")) (Some "a man") "his look, not what he hides"
              Expect.equal (lead (drawn "guest")) (Some "a dwarf") "a concept the arc did not write is still read"

              Expect.stringContains
                  (portraitPrompt engraving (drawn "knight"))
                  "The Hollow Knight, The Hollow Knight. Style:"
                  "its name alone"

              Expect.stringContains
                  (pagePrompt engraving { Shot = "A hall"; Mood = "" } [] [ drawn "knight"; drawn "spy" ])
                  "The Hollow Knight is the figure in <ref_image_0>; Pell is the person in <ref_image_1>;"
                  "nor called a person"
          }

          test "after a tear-out, pictures past the last page and portraits of characters gone are stale (issue #21)" {
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-stale-{Guid.NewGuid():N}")

              let pages =
                  [ pageOf 0 openingEvents None
                    pageOf
                        1
                        [ CharacterCreated
                              { tam with
                                  Location = opened.PartyLocation } ]
                        None ]

              try
                  for relative in
                      [ "pages/0.png"
                        "pages/1.png"
                        "pages/2.png"
                        "pages/notes.png"
                        "portraits/mira.png"
                        "portraits/old-tam.png"
                        "portraits/guard.png" ] do
                      let path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar))
                      Directory.CreateDirectory(Path.GetDirectoryName path |> string) |> ignore
                      File.WriteAllBytes(path, pngHeader 8 8)

                  Expect.equal (stale folder pages) [ "pages/2.png"; "portraits/guard.png" ] "page 2 torn out; no guard"

                  Expect.equal
                      (stale folder (List.take 1 pages))
                      [ "pages/1.png"; "pages/2.png"; "portraits/guard.png"; "portraits/old-tam.png" ]
                      "back to the opening: Old Tam was made on page 1"

                  Expect.equal (stale (Path.Combine(folder, "none")) pages) [] "no pictures yet"
              finally
                  if Directory.Exists folder then
                      Directory.Delete(folder, true)
          }

          test "looks: one per character until a description update changes how they are drawn (#44)" {
              let scar = DescriptionUpdated(EntityRef.Character mira.Id, "a fresh scar across her cheek")

              let pages =
                  [ pageOf 0 openingEvents None
                    pageOf
                        1
                        [ CharacterCreated
                              { tam with
                                  Location = opened.PartyLocation
                                  Description = "he knows every tide" } ]
                        None
                    pageOf 2 [ scar; DescriptionUpdated(EntityRef.Item(ItemId "rope"), "frayed") ] None
                    pageOf 3 [ XpGained(mira.Id, 300) ] None ]

              let looks = Portraits.looksOf pages
              Expect.equal (looks[tam.Id] |> List.map _.Text) [ tam.Visual ] "an NPC's first description is not a look"
              Expect.equal (looks[bram.Id] |> List.map _.Page) [ 0 ] "Bram never changes"

              Expect.equal
                  looks[mira.Id]
                  [ { Page = 0; Text = mira.Visual.Trim() }
                    { Page = 2
                      Text = $"{Portraits.sentence mira.Visual} Now: a fresh scar across her cheek." } ]
                  "the scar is a second look; the XP is not"

              let paths = Portraits.paths pages
              Expect.equal paths[mira.Id].Head "portraits/mira.png" "the first look keeps the old path"
              Expect.stringStarts (List.item 1 paths[mira.Id]) "portraits/mira/" "later looks in the character's folder"

              Expect.equal
                  (Portraits.at pages 1 |> Map.find mira.Id |> fst)
                  "portraits/mira.png"
                  "page 1: the first look"

              Expect.equal
                  (Portraits.at pages 3 |> Map.find mira.Id |> fst)
                  (List.item 1 paths[mira.Id])
                  "page 3: the scar"

              // Unchanged characters are drawn from exactly the same prompt as before #44.
              let first = Portraits.at pages 3
              let style = styleOf opened.Bible

              for character in
                  [ bram
                    { tam with
                        Description = "he knows every tide" } ] do
                  let _, look = first[character.Id]

                  Expect.equal
                      (portraitPrompt style (Portraits.drawn look character))
                      (portraitPrompt style character)
                      $"{character.Name}'s prompt"
          }

          test "an aside that updates a description changes the look too (#153)" {
              let aside =
                  { Question = "What does she look like now?"
                    Answer = "A fresh scar."
                    Requested = []
                    Rejected = []
                    Events = [ DescriptionUpdated(EntityRef.Character mira.Id, "a fresh scar across her cheek") ] }

              let pages =
                  [ pageOf 0 openingEvents None
                    { pageOf 1 [] None with
                        Asides = Some [ aside ] } ]

              let looks = Portraits.looksOf pages

              Expect.equal
                  looks[mira.Id]
                  [ { Page = 0; Text = mira.Visual.Trim() }
                    { Page = 1
                      Text = $"{Portraits.sentence mira.Visual} Now: a fresh scar across her cheek." } ]
                  "the aside's update is a second look"
          }

          test "a torn-out change of look leaves its portrait stale, and only that one (#44)" {
              let folder = Path.Combine(Path.GetTempPath(), $"rpggen-stale-looks-{Guid.NewGuid():N}")

              let pages =
                  [ pageOf 0 openingEvents None
                    pageOf 1 [ DescriptionUpdated(EntityRef.Character mira.Id, "soaked to the skin") ] None ]

              let scarred = Portraits.paths pages |> Map.find mira.Id |> List.item 1

              try
                  for relative in [ "portraits/mira.png"; scarred; "portraits/bram.png" ] do
                      let path = Path.Combine(folder, relative.Replace('/', Path.DirectorySeparatorChar))
                      Directory.CreateDirectory(Path.GetDirectoryName path |> string) |> ignore
                      File.WriteAllBytes(path, pngHeader 8 8)

                  Expect.equal (stale folder pages) [] "every look still on a page"

                  Expect.equal
                      (stale folder (List.take 1 pages))
                      [ scarred ]
                      "page 1 torn out: its look goes, the first stays"
              finally
                  if Directory.Exists folder then
                      Directory.Delete(folder, true)
          }

          test "pruning tries every stale picture: a locked one is reported, the rest still go (#71)" {
              // An open file blocks deletion only on Windows (Linux unlinks it anyway; CI runs on ubuntu).
              if not (OperatingSystem.IsWindows()) then
                  skiptest "file locks block deletion only on Windows"

              let root = Path.Combine(Path.GetTempPath(), $"rpggen-prune-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              let header =
                  { LogVersion = Store.currentLogVersion
                    Id = "pruned"
                    Title = "t"
                    Seed = 1UL
                    Created = DateTimeOffset.UnixEpoch
                    Parent = None
                    Style = None
                    Difficulty = None
                    Follows = None }

              let story: Store.Story =
                  { Header = header
                    Pages = [ pageOf 0 openingEvents None ] }

              let file (relative: string) =
                  Path.Combine(Store.folder stories header.Id, relative.Replace('/', Path.DirectorySeparatorChar))

              try
                  for relative in [ "pages/0.png"; "pages/1.png"; "pages/2.png"; "portraits/guard.png" ] do
                      Directory.CreateDirectory(Path.GetDirectoryName(file relative) |> string) |> ignore
                      File.WriteAllBytes(file relative, pngHeader 8 8)

                  // pages/1.png sorts first among the stale pictures: before #71 nothing after it was tried.
                  using (new FileStream(file "pages/1.png", FileMode.Open, FileAccess.Read, FileShare.None)) (fun _ ->
                      match prune stories story with
                      | Ok removed -> failtest $"a locked file was deleted? {removed}"
                      | Error errors ->
                          Expect.equal errors.Length 1 "one failure"
                          Expect.stringContains errors.Head "pages/1.png" "names the locked picture")

                  Expect.isTrue (File.Exists(file "pages/1.png")) "the locked one stays"
                  Expect.isFalse (File.Exists(file "pages/2.png")) "the page picture after it went"
                  Expect.isFalse (File.Exists(file "portraits/guard.png")) "and so did the portrait"
                  Expect.isTrue (File.Exists(file "pages/0.png")) "the opening's picture stays"
                  Expect.equal (prune stories story) (Ok [ "pages/1.png" ]) "unlocked, it goes next time"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "a program that does not answer in time is killed and reported, never waited for (#68)" {
              if OperatingSystem.IsWindows() then
                  let! quick =
                      Gpu.outputWithin
                          (TimeSpan.FromSeconds 10.0)
                          (Diagnostics.ProcessStartInfo("cmd", "/c echo 123"))
                          CancellationToken.None

                  Expect.equal
                      (quick |> Result.map (fun (output: string) -> output.Trim()))
                      (Ok "123")
                      "a program that answers"

                  let watch = Diagnostics.Stopwatch.StartNew()
                  // ping prints for 30 s; its output never ends in time.
                  let! hung =
                      Gpu.outputWithin
                          (TimeSpan.FromMilliseconds 300.0)
                          (Diagnostics.ProcessStartInfo("ping", "-n 30 127.0.0.1"))
                          CancellationToken.None

                  Expect.isLessThan watch.Elapsed.TotalSeconds 10.0 "not waited for"
                  Expect.equal hung (Error "ping did not answer within 0.3 s") "says why"
          }

          test "the state slice leaves out empty world-bible parts (issue #72)" {
              let full = Slice.stateSlice opened []
              Expect.stringContains full " Tone: " "a tale has a tone"

              let quiet =
                  { opened with
                      Bible =
                          { opened.Bible with
                              Tone = ""
                              Magic = " "
                              Limits = "" } }

              let slice = Slice.stateSlice quiet []
              let worldLine = slice.Split('\n') |> Array.find (fun line -> line.StartsWith "WORLD:") |> _.TrimEnd()
              Expect.equal worldLine $"WORLD: {opened.Bible.Title}. Genre: {opened.Bible.Genre}." "no bare labels"
          }

          test "PNG size from the header" {
              Expect.equal (pngSize (pngHeader 768 1024)) (Ok(768, 1024)) "size"
              Expect.isError (pngSize (Encoding.ASCII.GetBytes "not an image at all, really")) "not a PNG"
              Expect.isError (pngSize [| 0x89uy |]) "too short"
          }

          testTask "page: missing portraits, then the page image with them as references, then /free" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")
              let storyId = "test-story"

              let story: Store.Story =
                  { Header =
                      { LogVersion = Store.currentLogVersion
                        Id = storyId
                        Title = "test"
                        Seed = 1UL
                        Created = DateTimeOffset.UnixEpoch
                        Parent = None
                        Style = None
                        Difficulty = None
                        Follows = None }
                    Pages =
                      [ pageOf 0 openingEvents None
                        pageOf
                            1
                            []
                            (Some
                                { Shot = "Bram holds the rope while Mira climbs"
                                  Mood = "tense" }) ] }

              let comfy (request: Seen) (earlier: Seen list) =
                  match request.Path with
                  | "/upload/image" -> 200, utf8 """{"name":"x.png","subfolder":"rpggen","type":"input"}"""
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" -> 200, utf8 (succeeded (path.Substring 9))
                  | "/view" -> 200, pngHeader 768 1024
                  | "/free" -> 200, [||]
                  | _ -> 404, [||]

              try
                  let fake = new FakeComfy(comfy)
                  let client = clientOf fake
                  // Its steps are spans for the viewer (#463).
                  let! first, steps =
                      workOf (fun () ->
                          Illustrate.page client idleGpu (Store.StoriesRoot root) story 1 CancellationToken.None)

                  let first = Expect.wantOk first "illustrated"

                  Expect.equal
                      steps
                      [ "words", []
                        "room", []
                        "draw", [ "portrait" ]
                        "draw", [ "portrait" ]
                        "draw", [ "page" ]
                        "free", [] ]
                      "its steps, and nobody named"

                  Expect.equal first.Image "pages/1.png" "relative, forward slashes"

                  Expect.equal
                      first.Portraits
                      [ "portraits/mira.png"; "portraits/bram.png" ]
                      "both portraits made (cast order)"

                  Expect.equal first.Cast [ CharacterId "mira"; CharacterId "bram" ] "cast"
                  Expect.equal first.Seed (pageSeed storyId 1) "seed"

                  Expect.containsAll
                      first.Timings.Keys
                      [ "words"; "portrait-bram"; "portrait-mira"; "page"; "free" ]
                      "timings"

                  Expect.equal (first.GpuBefore, first.Freed) (18000, Ok 18000) "GPU before and after"

                  for relative in [ "pages/1.png"; "portraits/mira.png"; "portraits/bram.png" ] do
                      Expect.isTrue (File.Exists(Path.Combine(root, storyId, relative))) $"{relative} written"

                  Expect.equal first.WordsOnCpu None "the GPU read the words"

                  let prompts = promptsOf fake
                  Expect.equal prompts.Length 4 "the words, two portraits and a page"

                  Expect.equal
                      (Regex.Matches(prompts[0], "SaveConditioning").Count)
                      3
                      "the words of all three in one go"

                  // Each picture loads its own words, in the order they were read, and names no text encoder.
                  let saved =
                      Regex.Matches(prompts[0], "words/([0-9a-f]{32})") |> Seq.map _.Groups[1].Value |> List.ofSeq

                  for drawing, name in List.zip prompts.Tail saved do
                      Expect.stringContains drawing $"\"conditioning_name\":\"{wordsFile name}\"" "its words"
                      Expect.isFalse (drawing.Contains "CLIPLoader") "no text encoder beside FLUX.3"

                  let asked =
                      fake.Seen |> List.map _.Path |> List.filter (fun path -> path = "/prompt" || path = "/free")

                  Expect.equal
                      asked
                      [ "/prompt"; "/free"; "/prompt"; "/prompt"; "/prompt"; "/free" ]
                      "the text encoder leaves before FLUX.3 comes"

                  Expect.stringContains prompts[3] "\"class_type\":\"ReferenceMultiLatent\"" "page uses references"

                  Expect.stringContains
                      prompts[0]
                      "Mira is the person in <ref_image_0>; Bram is the person in <ref_image_1>"
                      "prompt cites the cast"

                  let uploads = fake.Seen |> List.filter (fun request -> request.Path = "/upload/image")
                  Expect.equal uploads.Length 2 "both references uploaded"
                  Expect.stringContains uploads[0].Body "filename=test-story-mira.png" "story-unique upload name"
                  Expect.equal (fake.Seen |> List.last |> _.Path) "/free" "freed at the end"

                  // One portrait alone (#328): as the page's drawing made it, so the page below draws none again.
                  let bram = Path.Combine(root, storyId, "portraits", "bram.png")
                  File.Delete bram
                  let alone = new FakeComfy(comfy)

                  let! painted, steps =
                      workOf (fun () ->
                          Illustrate.portrait
                              (clientOf alone)
                              idleGpu
                              (Store.StoriesRoot root)
                              story
                              (CharacterId "bram")
                              CancellationToken.None)

                  Expect.equal (Expect.wantOk painted "painted").Image "portraits/bram.png" "at its place"
                  Expect.equal steps [ "words", []; "room", []; "draw", [ "portrait" ]; "free", [] ] "and nothing else"
                  Expect.isTrue (File.Exists bram) "written"

                  // The same person in the character library (#634): the same words in the default style, and nobody is waited for after.
                  let shown = new FakeComfy(comfy)
                  let idle = Threading.Tasks.TaskCompletionSource()
                  let file = Path.Combine(root, "kept.png")

                  let sitter =
                      (Evolve.fold Evolve.empty (Evolve.pageEvents story.Pages.Head)).Characters[CharacterId "bram"]

                  let! kept =
                      Illustrate.face (clientOf shown) idleGpu file sitter (idle.SetResult) CancellationToken.None

                  Expect.equal
                      (Expect.wantOk kept "painted").Prompt
                      (Illustrate.portraitPrompt Illustrate.defaultStyle.Prompt sitter)
                      "a portrait's own prompt"

                  Expect.isTrue (Store.isWholePng file && idle.Task.IsCompleted) "where it was asked for"
                  Expect.equal (shown.Seen |> List.last |> _.Path) "/free" "and the card is freed"

                  // The words are of one picture here, so their file has another name, as every request has its own ids; the rest is the same.
                  let nameless (prompt: string) = Regex.Replace(prompt, "[0-9a-f-]{32,}", "id")

                  Expect.equal
                      (promptsOf alone |> List.last |> nameless)
                      (nameless prompts[2])
                      "the page's own drawing of him"

                  // Again: the portraits are on disk now, so only the page is made.
                  let again = new FakeComfy(comfy)

                  let! second =
                      Illustrate.page (clientOf again) idleGpu (Store.StoriesRoot root) story 1 CancellationToken.None

                  Expect.equal (Expect.wantOk second "again").Portraits [] "no portrait remade"

                  Expect.equal
                      (again.Seen |> List.filter (fun request -> request.Path = "/prompt") |> List.length)
                      2
                      "the words and the page"

                  // A portrait cut short on disk (a crash mid-write) is missing: it is drawn again, whole (#240).
                  let mira = Path.Combine(root, storyId, "portraits", "mira.png")
                  let whole = File.ReadAllBytes mira
                  File.WriteAllBytes(mira, whole[.. whole.Length - 5])
                  let redraw = new FakeComfy(comfy)

                  let! third =
                      Illustrate.page (clientOf redraw) idleGpu (Store.StoriesRoot root) story 1 CancellationToken.None

                  Expect.equal (Expect.wantOk third "a third time").Portraits [ "portraits/mira.png" ] "Mira's again"
                  Expect.equal (File.ReadAllBytes mira) whole "written whole"
                  Expect.isFalse (File.Exists(mira + ".part")) "no part file left"

                  let! missing =
                      Illustrate.page (clientOf again) idleGpu (Store.StoriesRoot root) story 7 CancellationToken.None

                  Expect.equal missing (Error "story test-story has no page 7") "no such page"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask
              "page: a changed look redraws the portrait with the same seed, keeps the old one, and the plate uses the new (#44)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")
              let storyId = "test-story"

              let climb =
                  Some
                      { Shot = "Mira climbs the rope Bram holds"
                        Mood = "" }

              let story: Store.Story =
                  { Header =
                      { LogVersion = Store.currentLogVersion
                        Id = storyId
                        Title = "test"
                        Seed = 1UL
                        Created = DateTimeOffset.UnixEpoch
                        Parent = None
                        Style = None
                        Difficulty = None
                        Follows = None }
                    Pages =
                      [ pageOf 0 openingEvents None
                        pageOf 1 [] climb
                        pageOf
                            2
                            [ DescriptionUpdated(EntityRef.Character mira.Id, "a fresh scar across her cheek") ]
                            climb ] }

              // Each picture a different height, so a reference shows which portrait it was cut from.
              let comfy (request: Seen) (earlier: Seen list) =
                  match request.Path with
                  | "/upload/image" -> 200, utf8 """{"name":"x.png","subfolder":"rpggen","type":"input"}"""
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" -> 200, utf8 (succeeded (path.Substring 9))
                  | "/view" ->
                      200,
                      pngHeader 768 (1000 + (earlier |> List.filter (fun seen -> seen.Path = "/view") |> List.length))
                  | "/free" -> 200, [||]
                  | _ -> 404, [||]

              let prompts (fake: FakeComfy) =
                  fake.Seen |> List.filter (fun request -> request.Path = "/prompt") |> List.map _.Body

              let uploads (fake: FakeComfy) =
                  fake.Seen |> List.filter (fun request -> request.Path = "/upload/image") |> List.map _.Body

              let scarred = Portraits.paths story.Pages |> Map.find mira.Id |> List.item 1

              let file (relative: string) =
                  Path.Combine(root, storyId, relative.Replace('/', Path.DirectorySeparatorChar))

              try
                  let before = new FakeComfy(comfy)

                  let! first =
                      Illustrate.page
                          (clientOf before)
                          unreadGpu
                          (Store.StoriesRoot root)
                          story
                          1
                          CancellationToken.None

                  Expect.equal
                      (Expect.wantOk first "page 1").Portraits
                      [ "portraits/mira.png"; "portraits/bram.png" ]
                      "first looks"

                  let firstPortrait = prompts before |> List.head

                  let after = new FakeComfy(comfy)

                  let! second =
                      Illustrate.page (clientOf after) unreadGpu (Store.StoriesRoot root) story 2 CancellationToken.None

                  let second = Expect.wantOk second "page 2"
                  Expect.equal second.Portraits [ scarred ] "only Mira is drawn again"
                  Expect.isTrue (File.Exists(file "portraits/mira.png")) "the old portrait is kept"
                  Expect.isTrue (File.Exists(file scarred)) "the new one beside it"

                  let redrawn = prompts after |> List.head
                  Expect.stringContains redrawn "Now: a fresh scar across her cheek." "the new look"
                  Expect.isFalse (firstPortrait.Contains "fresh scar") "the first had none"
                  let seed = $"\"seed\":{portraitSeed storyId mira.Id}"
                  Expect.stringContains firstPortrait seed "the portrait seed"
                  Expect.stringContains redrawn seed "the same seed"

                  let plate = prompts after |> List.last
                  Expect.stringContains plate "Mira: " "the plate describes Mira"
                  Expect.stringContains plate "Now: a fresh scar across her cheek." "as she looks now"
                  let named = uploads after

                  Expect.stringContains
                      named[0]
                      $"filename={Illustrate.uploadName storyId scarred}"
                      "the new portrait is Mira's reference"

                  Expect.stringContains named[1] "filename=test-story-bram.png" "Bram's is unchanged"

                  Expect.notEqual
                      (Illustrate.uploadName storyId scarred)
                      "test-story-mira.png"
                      "a look has its own upload name"

                  // Page 1 again: drawn as Mira looked then, from the first portrait, and nothing redrawn.
                  let again = new FakeComfy(comfy)

                  let! back =
                      Illustrate.page (clientOf again) unreadGpu (Store.StoriesRoot root) story 1 CancellationToken.None

                  Expect.equal (Expect.wantOk back "page 1 again").Portraits [] "no portrait drawn"

                  Expect.stringContains
                      (uploads again |> List.head)
                      "filename=test-story-mira.png"
                      "the first look's portrait"

                  Expect.isFalse ((prompts again |> List.last).Contains "fresh scar") "no fresh scar yet on page 1"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "page: /history failing for a moment still gets the picture (#79)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")

              let story: Store.Story =
                  { Header =
                      { LogVersion = Store.currentLogVersion
                        Id = "s"
                        Title = "t"
                        Seed = 1UL
                        Created = DateTimeOffset.UnixEpoch
                        Parent = None
                        Style = None
                        Difficulty = None
                        Follows = None }
                    Pages = [ pageOf 0 openingEvents None ] }

              // Every /history read fails twice (a 500, then a refused connection) before the prompt is done.
              let comfy (request: Seen) (earlier: Seen list) =
                  match request.Path with
                  | "/upload/image" -> 200, utf8 """{"name":"x.png","subfolder":"rpggen","type":"input"}"""
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" ->
                      match earlier |> List.filter (fun seen -> seen.Path = path) |> List.length with
                      | 0 -> 500, utf8 "Internal Server Error"
                      | 1 -> raise (Net.Http.HttpRequestException "connection refused")
                      | _ -> 200, utf8 (succeeded (path.Substring 9))
                  | "/view" -> 200, pngHeader 768 1024
                  | "/free" -> 200, [||]
                  | _ -> 404, [||]

              try
                  let fake = new FakeComfy(comfy)

                  let! result =
                      Illustrate.page (clientOf fake) idleGpu (Store.StoriesRoot root) story 0 CancellationToken.None

                  Expect.equal (Expect.wantOk result "illustrated").Image "pages/0.png" "the picture"

                  Expect.isFalse
                      (fake.Seen |> List.exists (fun request -> request.Path = "/interrupt"))
                      "nothing interrupted"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "page: what is no whole picture is not given as one (#594)" {
              let garbled (request: Seen) earlier =
                  match request.Path with
                  // The page's own: the portraits are uploaded for it by then.
                  | "/view" when count "/upload/image" earlier > 0 -> 200, utf8 "<html>busy</html>"
                  | _ -> willing request earlier

              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")

              try
                  let! made =
                      Illustrate.page
                          (clientOf (new FakeComfy(garbled)))
                          (unreadGpu)
                          (Store.StoriesRoot root)
                          opening
                          0
                          CancellationToken.None

                  Expect.stringContains (Expect.wantError made "no picture") "not a whole PNG" "why"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "page: a failed image still frees ComfyUI" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")

              let story: Store.Story =
                  { Header =
                      { LogVersion = Store.currentLogVersion
                        Id = "s"
                        Title = "t"
                        Seed = 1UL
                        Created = DateTimeOffset.UnixEpoch
                        Parent = None
                        Style = None
                        Difficulty = None
                        Follows = None }
                    Pages = [ pageOf 0 openingEvents None ] }

              let failing (request: Seen) _ =
                  match request.Path with
                  | "/prompt" -> 400, utf8 """{"error":{"message":"Value not in list: unet_name"},"node_errors":{}}"""
                  | "/free" -> 200, [||]
                  | _ -> 404, [||]

              try
                  let fake = new FakeComfy(failing)

                  let! result =
                      Illustrate.page (clientOf fake) unreadGpu (Store.StoriesRoot root) story 0 CancellationToken.None

                  Expect.stringContains (Expect.wantError result "failed") "Value not in list: unet_name" "reason"
                  Expect.isTrue (fake.Seen |> List.exists (fun request -> request.Path = "/free")) "freed anyway"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "page: cancelled while the image runs, ComfyUI is still freed" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")

              let story: Store.Story =
                  { Header =
                      { LogVersion = Store.currentLogVersion
                        Id = "s"
                        Title = "t"
                        Seed = 1UL
                        Created = DateTimeOffset.UnixEpoch
                        Parent = None
                        Style = None
                        Difficulty = None
                        Follows = None }
                    Pages = [ pageOf 0 openingEvents None ] }

              // Queued, then never finished.
              let stuck (request: Seen) _ =
                  match request.Path with
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" -> 200, utf8 "{}"
                  | _ -> 200, [||]

              let fake = new FakeComfy(stuck)

              let client = (clientOf fake)

              let cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds 100.0)

              try
                  let! result = Illustrate.page client unreadGpu (Store.StoriesRoot root) story 0 cancel.Token
                  Expect.equal result (Error "cancelled") "cancelled"
                  let free = fake.Seen |> List.tryFind (fun request -> request.Path = "/free")
                  Expect.equal (free |> Option.map _.Method) (Some "POST") "POST /free sent despite the cancellation"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "page: memory that does not come back after /free keeps the picture and says why" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")

              let story: Store.Story =
                  { Header =
                      { LogVersion = Store.currentLogVersion
                        Id = "s"
                        Title = "t"
                        Seed = 1UL
                        Created = DateTimeOffset.UnixEpoch
                        Parent = None
                        Style = None
                        Difficulty = None
                        Follows = None }
                    Pages = [ pageOf 0 openingEvents None ] }

              let comfy (request: Seen) _ =
                  match request.Path with
                  | "/upload/image" -> 200, utf8 """{"name":"x.png","subfolder":"rpggen","type":"input"}"""
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" -> 200, utf8 (succeeded (path.Substring 9))
                  | "/view" -> 200, pngHeader 768 1024
                  | "/free" -> 200, [||]
                  | _ -> 404, [||]

              // 18,000 MiB before the page; 23,000 ever after (another process grew, or ComfyUI kept its models).
              let readings = Collections.Concurrent.ConcurrentQueue [ 18000 ]

              let gpu (_: CancellationToken) =
                  Threading.Tasks.Task.FromResult(
                      match readings.TryDequeue() with
                      | true, megabytes -> Ok megabytes
                      | _ -> Ok 23000
                  )

              try
                  let! result =
                      Illustrate.page
                          (clientOf (new FakeComfy(comfy)))
                          gpu
                          (Store.StoriesRoot root)
                          story
                          0
                          CancellationToken.None

                  let illustration = Expect.wantOk result "the picture is kept"
                  Expect.equal illustration.Image "pages/0.png" "made"
                  Expect.isTrue (File.Exists(Path.Combine(root, "s", "pages", "0.png"))) "on disk"
                  let error = Expect.wantError illustration.Freed "not freed"
                  Expect.stringStarts error "ComfyUI did not free its memory: GPU memory still 23000 MiB" "reason"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask
              "a story's style preset draws its portraits, its pages and its cover; an old story keeps its bible's (#10)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")
              let watercolour = (tryStyle "watercolour").Value

              let storyOf id style : Store.Story =
                  { Header =
                      { LogVersion = Store.currentLogVersion
                        Id = id
                        Title = "test"
                        Seed = 1UL
                        Created = DateTimeOffset.UnixEpoch
                        Parent = None
                        Style = style
                        Difficulty = None
                        Follows = None }
                    Pages =
                      [ pageOf 0 openingEvents None
                        pageOf
                            1
                            []
                            (Some
                                { Shot = "Bram holds the rope while Mira climbs"
                                  Mood = "tense" }) ] }

              let comfy (request: Seen) (_: Seen list) =
                  match request.Path with
                  | "/upload/image" -> 200, utf8 """{"name":"x.png","subfolder":"rpggen","type":"input"}"""
                  | "/prompt" -> 200, utf8 """{"prompt_id":"x"}"""
                  | path when path.StartsWith "/history/" -> 200, utf8 (succeeded (path.Substring 9))
                  | "/view" -> 200, pngHeader 768 1024
                  | "/free" -> 200, [||]
                  | _ -> 404, [||]

              let prompts (fake: FakeComfy) =
                  fake.Seen |> List.filter (fun request -> request.Path = "/prompt") |> List.map _.Body

              try
                  // A preset story: two portraits and the page, then (portraits on disk) the cover.
                  let styled = storyOf "styled" (Some "watercolour")
                  let pageFake = new FakeComfy(comfy)

                  let! page =
                      Illustrate.page
                          (clientOf pageFake)
                          unreadGpu
                          (Store.StoriesRoot root)
                          styled
                          1
                          CancellationToken.None

                  Expect.isOk page "page drawn"
                  let coverFake = new FakeComfy(comfy)

                  let! cover =
                      Illustrate.cover
                          (clientOf coverFake)
                          unreadGpu
                          (Store.StoriesRoot root)
                          styled
                          CancellationToken.None

                  Expect.isOk cover "cover drawn"
                  let drawn = prompts pageFake @ prompts coverFake
                  Expect.equal drawn.Length 4 "two portraits, a page and a cover"

                  for body in drawn do
                      Expect.stringContains body $"Style: {watercolour.Prompt}." "the preset's prompt"
                      Expect.isFalse (body.Contains engraving) "not the bible's engraving"

                  // A story begun before presets (no Style): its bible's style, as before.
                  let old = storyOf "old" None
                  let oldFake = new FakeComfy(comfy)

                  let! oldPage =
                      Illustrate.page (clientOf oldFake) unreadGpu (Store.StoriesRoot root) old 1 CancellationToken.None

                  Expect.isOk oldPage "old page drawn"
                  let bibleStyle = styleOf (worldAt old.Pages 1).Bible

                  for body in prompts oldFake do
                      Expect.stringContains body $"Style: {bibleStyle}." "the bible's style"
                      Expect.isFalse (body.Contains watercolour.Prompt) "no preset"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          // #34: any doubt about the GPU's text encoder means the CPU reads the words, never a failed picture.
          for name, gpu, comfy, reason in
              [ "no room", gpuReading [ 24400 ] 23900, willing, "no room for the text encoder: 24400 MiB in use"
                "no reading of the memory",
                (fun _ -> Threading.Tasks.Task.FromResult(Error "no nvidia-smi")),
                willing,
                "no nvidia-smi"
                "the words refused",
                idleGpu,
                (fun request earlier ->
                    if request.Path = "/prompt" && request.Body.Contains "SaveConditioning" then
                        400, utf8 "{}"
                    else
                        willing request earlier),
                "/prompt 400"
                "the text encoder failed",
                idleGpu,
                (fun request earlier ->
                    match earlier |> List.filter (fun seen -> seen.Path = "/prompt") with
                    | [ words ] when request.Path.StartsWith "/history/" && words.Body.Contains "SaveConditioning" ->
                        200,
                        utf8
                            $"""{{"{request.Path.Substring 9}":{{"outputs":{{}},"status":{{"status_str":"error","completed":false,"messages":[]}}}}}}"""
                    | _ -> willing request earlier),
                "ComfyUI reported an error"
                "/free refused",
                idleGpu,
                (fun request earlier -> if request.Path = "/free" then 500, [||] else willing request earlier),
                "/free 500"
                "the text encoder does not finish",
                idleGpu,
                (fun request earlier ->
                    match earlier |> List.filter (fun seen -> seen.Path = "/prompt") with
                    | [ _ ] when request.Path.StartsWith "/history/" -> 200, utf8 "{}"
                    | _ -> willing request earlier),
                "no image after"
                "the words' file not found (a ComfyUI started without comfy/words.yaml, or emptied since)",
                idleGpu,
                (fun request earlier ->
                    if request.Path = "/prompt" && request.Body.Contains "ConditioningLoader" then
                        400, utf8 "{}"
                    else
                        willing request earlier),
                "/prompt 400"
                "the drawing from the words' file failed",
                idleGpu,
                (fun request earlier ->
                    let last = earlier |> List.tryFindBack (fun seen -> seen.Path = "/prompt")

                    match last with
                    | Some drawing when
                        request.Path.StartsWith "/history/" && drawing.Body.Contains "ConditioningLoader"
                        ->
                        200,
                        utf8
                            $"""{{"{request.Path.Substring 9}":{{"outputs":{{}},"status":{{"status_str":"error","completed":false,"messages":[]}}}}}}"""
                    | _ -> willing request earlier),
                "ComfyUI reported an error" ] do
              testTask $"the CPU reads the words: {name} (#34)" {
                  let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")

                  try
                      let fake = new FakeComfy(comfy)

                      let! result =
                          Illustrate.page (hasty fake) gpu (Store.StoriesRoot root) opening 0 CancellationToken.None

                      let illustration = Expect.wantOk result "the picture is made all the same"
                      Expect.isTrue (File.Exists(Path.Combine(root, "s", "pages", "0.png"))) "on disk"
                      Expect.stringContains (illustration.WordsOnCpu |> Option.defaultValue "") reason "says why"
                      let last = promptsOf fake |> List.last
                      Expect.stringContains last "\"device\":\"cpu\"" "the page's words read on the CPU"
                      Expect.equal (fake.Seen |> List.last |> _.Path) "/free" "freed at the end"

                      // Whatever became of the text encoder, it is told to leave before the next prompt.
                      let afterWords =
                          fake.Seen
                          |> List.skipWhile (fun seen -> not (seen.Body.Contains "SaveConditioning"))
                          |> List.skip (if name.StartsWith "no r" then 0 else 1)
                          |> List.map _.Path
                          |> List.filter (fun path -> path = "/prompt" || path = "/free")

                      Expect.equal
                          (List.tryHead afterWords)
                          (if name.StartsWith "no r" then None else Some "/free")
                          "no words sent without room or a reading; else /free next"

                      let tried = promptsOf fake |> List.filter (fun body -> body.Contains "ConditioningLoader")

                      Expect.isLessThanOrEqual
                          tried.Length
                          1
                          "after one words file that did not do, the rest are not tried"
                  finally
                      if Directory.Exists root then
                          Directory.Delete(root, true)
              }

          testTask "the CPU reads the words: the text encoder's memory did not come back (#34)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")
              let readings = Collections.Concurrent.ConcurrentQueue [ 18000 ]

              let gpu (_: CancellationToken) =
                  Threading.Tasks.Task.FromResult(
                      match readings.TryDequeue() with
                      | true, first -> Ok first
                      | _ -> Ok 22700
                  )

              try
                  let fake = new FakeComfy(willing)

                  let! result =
                      Illustrate.page (clientOf fake) gpu (Store.StoriesRoot root) opening 0 CancellationToken.None

                  let illustration = Expect.wantOk result "the picture is made all the same"
                  Expect.stringContains (illustration.WordsOnCpu |> Option.defaultValue "") "still 22700 MiB" "says why"

                  for drawing in (promptsOf fake).Tail do
                      Expect.stringContains drawing "\"device\":\"cpu\"" "every picture's words read on the CPU"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "a ComfyUI that is not running is not waited for (#479)" {
              let fake =
                  new FakeComfy(fun _ _ ->
                      raise (Net.Http.HttpRequestException(Net.Http.HttpRequestError.ConnectionError, "refused")))

              let! freed = Illustrate.freeAndSettle (clientOf fake) idleGpu (Ok 18000)
              Expect.stringStarts (Expect.wantError freed "nothing was freed") Comfy.notRunning "why"
              Expect.hasLength fake.Seen 1 "asked once"
          }

          testTask "a /free that ComfyUI missed, one it refused and a failed reading are tried again (#34)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")

              let frees (seen: Seen list) = seen |> List.filter (fun request -> request.Path = "/free") |> List.length

              let fake =
                  new FakeComfy(fun request earlier ->
                      // The second is refused.
                      if request.Path = "/free" && frees earlier = 1 then 500, [||] else willing request earlier)

              // The encoder leaves only after the fourth /free; the reading after the third fails.
              let gpu (_: CancellationToken) =
                  Threading.Tasks.Task.FromResult(
                      match frees fake.Seen with
                      | 0 -> Ok 18000
                      | 3 -> Error "nvidia-smi failed: once"
                      | sent when sent < 4 -> Ok 23000
                      | _ -> Ok 18600
                  )

              try
                  let! result =
                      Illustrate.page (clientOf fake) gpu (Store.StoriesRoot root) opening 0 CancellationToken.None

                  let illustration = Expect.wantOk result "drawn"
                  Expect.equal illustration.WordsOnCpu None "the GPU read the words"

                  let before =
                      fake.Seen |> List.takeWhile (fun request -> not (request.Body.Contains "ConditioningLoader"))

                  Expect.isGreaterThanOrEqual (frees before) 4 "FLUX.3 waited for the fourth"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          for name, gpu, encoded in
              [ "the text encoder does not leave", gpuReading [ 22100 ] 27300, true
                "another program holds the card", gpuReading [] 25000, false ] do
              testTask $"no picture over the hard ceiling: {name} (#34)" {
                  let root = Path.Combine(Path.GetTempPath(), $"rpggen-illustrate-{Guid.NewGuid():N}")

                  try
                      let fake = new FakeComfy(willing)

                      let! result =
                          Illustrate.page (clientOf fake) gpu (Store.StoriesRoot root) opening 0 CancellationToken.None

                      Expect.stringStarts (Expect.wantError result "no picture") Illustrate.noRoom "says why"

                      Expect.equal
                          (promptsOf fake |> List.map _.Contains("SaveConditioning"))
                          (if encoded then [ true ] else [])
                          "FLUX.3 is never asked for"

                      Expect.equal (fake.Seen |> List.last |> _.Path) "/free" "freed at the end"
                  finally
                      if Directory.Exists root then
                          Directory.Delete(root, true)
              } ]
