// A finished spike: it last compiled at v2 491947e3 (24 Dec). #373 to #375 changed `Illustrate.pagePrompt` after that; to run it again, check that commit out.
// #362: what a story's pages give outside a turn, for comparing two builds (see replay.fsx, run.sh): the rules' answer to
// every act each party member could try there (each spell, feature, attack, check, order and command line), and what the
// server reads from the pages (pictures' prompts, music, voices, the table sheet, the chart, the chronicle's request, a
// sequel's world, the traders' counters). One hash a page and part; `--show <key>` writes one in full.
#load "../../.run/s362/refs.fsx"

open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let argument name =
    let args = fsi.CommandLineArgs
    args |> Array.tryFindIndex ((=) name) |> Option.map (fun at -> args[at + 1])

let out = argument "--out" |> Option.get
let shard, shards = (argument "--shard" |> Option.get).Split '/' |> fun parts -> int parts[0], int parts[1]
let show = argument "--show"

let short (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text)).Substring(0, 12)

type Line = { Scenario: string; Seed: int; Page: Page }

/// Everything `member'` could try here.
let kinds (world: World) (member': Character) =
    let here = World.present world |> List.map _.Id |> List.truncate 6
    let held = World.itemsHeldBy member'.Id world

    [ for target in here do
          Attack(target, None)

          for item in held |> List.filter _.Kind.IsWeapon do
              Attack(target, Some item.Id)

          Contest(SkillCheck Athletics, target, SkillCheck Athletics)
          Contest(SkillCheck Persuasion, target, SkillCheck Insight)

          for spell in Spells.spells do
              Cast(SpellId spell.Key, [ target ])

          for feature in Features.usable do
              UseFeature(FeatureId feature.Key, Some target)
      for spell in Spells.spells do
          Cast(SpellId spell.Key, [])
          Cast(SpellId spell.Key, here)
      for feature in Features.usable do
          UseFeature(FeatureId feature.Key, None)
      for difficulty in [ Easy; Medium; Hard ] do
          Check("trying", SkillCheck Stealth, difficulty, Normal, None)
          Check("trying", SkillCheck Medicine, difficulty, Advantage, None)
          Check("trying", SavingThrow Dexterity, difficulty, Disadvantage, None)
      TakeRest ShortRest
      TakeRest LongRest
      Dodge "holding"
      Yield "enough"
      NoRoll "looking" ]

let attempt (work: unit -> string) =
    try
        work ()
    with error ->
        "RAISED " + error.GetBaseException().Message

let round (number: int) (world: World) foes (action: PlannedAction) =
    match Combat.playRoundAnswered RulingAnswers.none None 11UL number world foes [] [ action ] with
    | None -> "no round"
    | Some play -> $"{Json.serialize (play.Outcome.Rolls, play.Outcome.Events)} %A{play.Orders} {Json.serialize (Combat.close play.Outcome.World)}"

let acts (key: string) (number: int) (world: World) =
    let party = world.Party |> List.choose world.Characters.TryFind

    [ for member' in party do
          for kind in kinds world member' do
              let action =
                  { Actor = member'.Id
                    Intent = $"{member'.Name} tries it"
                    Kind = kind }

              for difficulty in [ None; Some StoryDifficulty.Hard ] do
                  attempt (fun () ->
                      let played = Mechanics.runAnswered difficulty RulingAnswers.none (Rng.forPageMixed 11UL number) world [ action ]
                      Json.serialize (played.Rolls, played.Events))

              if world.Combat.IsSome then
                  attempt (fun () ->
                      round number world [] action)
              else
                  attempt (fun () ->
                      let foes = Combat.partyAttacks 11UL number world [ action ] |> Combat.startingFoes world

                      if foes.IsEmpty then
                          ""
                      else
                          round number world foes action) ]
    |> String.concat "\n"

let commands (world: World) =
    let offered = Commands.completions world
    let names = [ for character in world.Characters.Values -> character.Name ] |> List.truncate 8
    let items = [ for item in world.Items.Values -> item.Name ] |> List.truncate 12
    let exits = Commands.exits world |> List.map _.Label

    let lines =
        [ "/rest short"
          "/rest"
          "/dodge"
          "/yield we give up"
          "/nonsense"
          for name in names do
              $"/attack {name}"
              $"/say {name} \"hello\""
              $"/say {name}"
              $"/recruit {name}"
              $"/recruit {name} with Persuasion"
              $"{name}: /dodge"

              for item in items do
                  $"/attack {name} with {item}"
                  $"/give {item} to {name}"
                  $"/use {item} on {name}"
          for item in items do
              $"/use {item}"
          for exit in exits do
              $"/go {exit}"
              $"/flee {exit}"
          for skill in [ "stealth"; "arcana"; "perseption"; "" ] do
              $"/check {skill}"

              for name in names do
                  $"/check {skill} for {name}" ]

    Json.serialize offered
    :: [ for line in lines ->
             attempt (fun () ->
                 let read = Commands.ofInput world line
                 let asked = Commands.recruit world line

                 let said =
                     match read with
                     | Some(Ok actions) -> Commands.said actions + "|" + Commands.roundSaid world actions
                     | _ -> ""

                 $"{line}: %A{read} %A{asked} {said}") ]
    |> String.concat "\n"

let questions (world: World) =
    [ for who in None :: (world.Party |> List.map Some) do
          for question in
              [ "How many hit points do I have?"
                "What spells can we cast?"
                "How much gold does the party have?"
                "What does fireball do?"
                "Are any of us hurt or poisoned?"
                "What is in my pack?"
                "How many spell slots are left?"
                "What is our armour class?"
                "Who rules this town?"
                for character in world.Characters.Values |> Seq.truncate 6 do
                    $"How is {character.Name} doing?" ] do
              attempt (fun () -> $"%A{Ask.answer world who question}") ]
    |> String.concat "\n"

let pictures (pages: Page list) (page: Page) =
    attempt (fun () ->
        let world = PlayersView.world pages (Illustrate.worldAt pages page.Number)
        let place = World.tryLocation world.PartyLocation world
        let shot = Illustrate.shotOf page world

        [ for style in Illustrate.styles do
              let cast = Illustrate.cast world shot.Shot page.Cast
              Illustrate.pagePrompt style.Prompt shot place cast
              Illustrate.coverPrompt style.Prompt "The Tale" place (Illustrate.coverCast world)

              for character in world.Characters.Values do
                  Illustrate.portraitPrompt style.Prompt character
          for character in world.Characters.Values do
              $"%A{Clips.description None character} {Clips.path character}" ]
        |> String.concat "\n")

let reads (pages: Page list) (page: Page) (world: World) =
    [ attempt (fun () -> $"%A{MusicMoods.ofPages pages}")
      attempt (fun () ->
          let people = Speakers.people pages
          let quotes = Speakers.quotes page.Narration
          $"%A{people |> List.map _.Name} %A{quotes} %A{quotes |> List.map (Speakers.sounds page.Narration)}")
      attempt (fun () -> $"%A{Chapters.ofPages pages} %A{Chapters.next pages}")
      attempt (fun () -> $"%A{Chart.drawn pages} %A{Chart.ofPages pages (PlayersView.world pages world)}")
      attempt (fun () -> $"%A{Links.broken world} %A{PlayersView.lookJobs pages world}")
      attempt (fun () -> String.concat "\n" (Invariants.checkPage (Evolve.ofPages (List.take (pages.Length - 1) pages)) page))
      attempt (fun () -> $"%A{Encounter.tierFor None} {Encounter.budget Low world} {Encounter.budget High world}")
      attempt (fun () ->
          let party = world.Party |> List.map (fun id -> world.Characters[id].Name)
          TablePrompts.chronicleUser "The Tale" party pages) ]
    |> String.concat "\n"

/// The counters of the traders here; where nobody trades, someone here opens a shop first.
let counters (world: World) =
    let world =
        if not world.Shops.IsEmpty then
            world
        else
            World.present world
            |> List.tryFind (fun character -> character.Kind = NonPlayer && character.Life = Alive)
            |> Option.map (fun trader -> Evolve.fold world [ ShopSet(trader.Id, Trade.openShop (Rng.forPageMixed 7UL 7) world trader) ])
            |> Option.defaultValue world

    [ for trader in world.Shops.Keys do
          attempt (fun () ->
              match Trade.shopOf world trader with
              | Error why -> why
              | Ok(_, shop) ->
                  let stock = Trade.stock shop
                  let shelf = Trade.shelf world trader shop
                  let pack = Trade.party world |> List.collect (Trade.pack world)

                  let deals: Trade.Deal list =
                      [ for coin in [ 0; 3; 25; -5 ] do
                            for name, _ in List.truncate 5 stock do
                                { Receiver = world.Party.Head
                                  Stock = Map [ name, 1 ]
                                  Goods = Map.empty
                                  Sold = Map.empty
                                  Coin = coin }
                            for good in shelf @ pack do
                                let sold = List.contains good pack

                                { Receiver = world.Party.Head
                                  Stock = Map.empty
                                  Goods = (if sold then Map.empty else Map [ good.Item.Id, 1 ])
                                  Sold = (if sold then Map [ good.Item.Id, 1 ] else Map.empty)
                                  Coin = coin } ]

                  [ $"%A{stock} %A{shelf} %A{pack}"
                    for deal in deals do
                        $"%A{Trade.terms world trader deal}"
                        $"%A{Trade.offer (Rng.forPageMixed 5UL 5) world trader deal}" ]
                  |> String.concat "\n") ]
    |> String.concat "\n"

/// The object check on the player's line, and on lines that throw gear or name a weapon, for each member.
let objects (world: World) (input: string) =
    attempt (fun () ->
        let members = world.Party |> List.choose world.Characters.TryFind
        let names = members |> List.map _.Name

        let lines =
            [ input
              for name in names do
                  $"{name} throws a flask of alchemist’s fire at the guard"
                  $"{names[0]} pours his flask of oil out while {name} scatters caltrops"
                  $"{name} asks the smith for a flask of oil and then throws her knife"
                  $"{name} parries its sword and fires his crossbow, then ducks his axe"
                  $"{name} swings the blade he carries" ]

        let copies =
            [ None; Some ""; Some "null"; Some "his weapon"; Some "her enchanted blade"; Some "the two arrows"; Some "her cloak" ]
            @ (world.Items.Values |> Seq.truncate 8 |> Seq.map (fun item -> Some("the " + item.Name)) |> List.ofSeq)

        [ for line in lines do
              $"%A{Objects.gearNamed line} %A{Objects.gearThrown line} {Objects.mayCue line}"

              for actor in members do
                  for kind in
                      [ Attack(actor.Id, None)
                        Check("why", SkillCheck Persuasion, Medium, Normal, None)
                        Contest(SkillCheck Athletics, actor.Id, SkillCheck Athletics) ] do
                      for copied in copies do
                          let action = { Actor = actor.Id; Intent = line; Kind = kind }
                          $"%A{Objects.checkAction world actor line action copied}"

                  for copied in copies |> List.choose id do
                      string (Objects.otherOwnerNamed world actor.Id line copied) ]
        |> String.concat "\n")

/// The table calls' requests, and how their answers are tidied (a page's own words stand in for an answer).
let tableCalls (pages: Page list) (page: Page) =
    attempt (fun () ->
        let journal = pages |> List.map _.Summary
        let people = journal |> List.truncate 2
        let long = page.Narration + " " + page.Beat

        [ TablePrompts.suggestUser "The sheet" people journal page.Narration
          TablePrompts.suggestUser "The sheet" [] [] ""
          TablePrompts.askUser "The sheet" people journal page.Narration [] people "What is here?"
          TablePrompts.askUser "The sheet" [] [] "" people [] "What is here?"
          TablePrompts.chapterTitleUser "The Tale" "The Mill" people journal page.Summary page.Narration
          TablePrompts.tidyMove long
          TablePrompts.tidyMove page.Input
          TablePrompts.tidyAnswer long
          TablePrompts.tidyAnswer page.Input
          $"%A{TablePrompts.tidyChapterTitle page.Input} %A{TablePrompts.chronicleDue pages}"
          Json.serialize (TablePrompts.foldedChronicle pages None)
          Json.serialize (TablePrompts.foldedChronicle pages (Some long))
          Json.serialize (TablePrompts.tidyChronicle pages { ThesePages = long; WholeStory = page.Summary })
          LookPrompts.personDescriber ]
        |> String.concat "\n")

let sequel (pages: Page list) =
    attempt (fun () ->
        match Sequel.ofBook "The Tale" pages with
        | Error why -> why
        | Ok sequel ->
            [ for seed in 1UL .. 5UL -> $"%A{Sequel.pick seed [] sequel}" ]
            @ [ Json.serialize sequel.World; Sequel.recall sequel; $"%A{sequel.Tale} %A{sequel.Fallen}" ]
            |> String.concat "\n")

let writer = new StreamWriter(Path.Combine(out, $"shard-{shard}.txt"))

let part (key: string) (work: unit -> string) =
    if show.IsNone || show = Some key then
        let text = attempt work
        writer.WriteLine $"{key}\t{short text}\t{text.Length}"

        if show = Some key then
            File.WriteAllText(Path.Combine(out, "show.txt"), text)

let mutable at = 0

for run in File.ReadAllLines((argument "--runs").Value) do
    let stories =
        if File.Exists(Path.Combine(run, "story.json")) then
            match Store.loadWith ignore (Store.StoriesRoot(Path.GetDirectoryName run)) (Path.GetFileName run) with
            | Ok story -> [ "story", story.Pages ]
            | Error _ -> []
        else
            File.ReadAllLines(Path.Combine(run, "pages.jsonl"))
            |> Array.choose (fun line -> Json.deserialize<Line> line |> Result.toOption)
            |> Array.groupBy (fun line -> $"{line.Scenario}-s{line.Seed}")
            |> Array.map (fun (story, lines) -> story, lines |> Array.map _.Page |> List.ofArray)
            |> List.ofArray

    for story, pages in stories do
        at <- at + 1

        if at % shards = shard then
            let key = $"{Path.GetFileName run}/{story}"
            part $"{key}/sequel" (fun () -> sequel pages)
            part $"{key}/written" (fun () -> pages |> List.map Json.serialize |> String.concat "\n")

            for index in 0 .. pages.Length - 1 do
                let told = List.take (index + 1) pages
                let world = Evolve.ofPages told
                part $"{key}/{index}/world" (fun () -> Json.serialize world)
                part $"{key}/{index}/commands" (fun () -> commands world)
                part $"{key}/{index}/questions" (fun () -> questions world)
                part $"{key}/{index}/pictures" (fun () -> pictures told pages[index])
                part $"{key}/{index}/reads" (fun () -> reads told pages[index] world)
                part $"{key}/{index}/objects" (fun () -> objects world pages[min (index + 1) (pages.Length - 1)].Input)
                part $"{key}/{index}/table" (fun () -> tableCalls told pages[index])
                part $"{key}/{index}/counters" (fun () -> counters world)

                if index % 4 = 1 || world.Combat.IsSome then
                    part $"{key}/{index}/acts" (fun () -> acts key index world)

            writer.Flush()

writer.Close()
