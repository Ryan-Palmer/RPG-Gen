/// The image checklist rules (docs/evals.md § 3) on every character text of the frozen picture set.
module RPGGen.Eval.Tests.ChecklistTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// Every character of the frozen set (evals/images/dev.jsonl), by name, and what the rules make of its text.
let frozen =
    [ "Bram",
      [ "broad man in his forties"
        "close-cropped grey beard"
        "scar across his left eyebrow"
        "dented steel breastplate"
        "blue tunic"
        "round wooden shield" ]
      "Cave Dweller", [ "hunched silhouette"; "glowing eyes" ]
      "Chapel Keeper", [ "man"; "hunched back"; "eyes clouded by cataracts" ]
      "City Watchman", [ "stout man"; "blue-and-gold tabard"; "carrying a heavy halberd" ]
      "Customs Clerk", [ "man"; "damp ink-stained livery"; "trembling hands" ]
      "Customs Official", [ "man"; "receding hairline"; "ink-stained fingers" ]
      "Fenn",
      [ "slender elf"
        "long silver-blond hair"
        "messy braid"
        "ink-stained fingers"
        "patched blue coat"
        "leather satchel of books" ]
      "Fisherman", [ "weathered man"; "heavy oilskin coat" ]
      "Gondolier", [ "large imposing man"; "soaked wool vest"; "holding a heavy oar" ]
      "Grey Wolf", [ "lean hungry-looking wolf"; "matted grey fur" ]
      "Hilde",
      [ "stocky dwarf woman"
        "long auburn hair in two thick braids"
        "battered plate-and-mail"
        "warhammer"
        "round shield bearing an anvil" ]
      "Hooded Figure", [ "silhouette"; "dark cloak" ]
      "Mira",
      [ "halfling woman"
        "short copper-red hair"
        "freckles"
        "green hooded cloak"
        "brown leather jerkin"
        "dagger at her belt" ]
      "Pip",
      [ "wiry young man"
        "shock of brown hair"
        "green hooded jerkin"
        "longbow across his back"
        "short sword"
        "map case" ]
      "Shadow Skulker", [ "skeletal figure"; "bones stained dark by old blood" ]
      "Shadowed Creature", [ "hunched silhouette" ]
      "Shadowy Figure", [ "hooded shape" ]
      "Skittering Shadow", [ "skeletal figure"; "bones stained dark by moisture" ]
      "Ysolde",
      [ "woman"
        "close-cropped black hair"
        "sea-grey robes"
        "silver anchor pendant"
        "mace at her hip" ] ]

/// The characters of the frozen set's stories, by name (one text per name: Visual is frozen at creation).
let frozenCharacters () =
    let path = Path.Combine(Context.repoRoot, "evals", "images", "dev.jsonl")

    match Images.readSet path with
    | Error error -> failwith error
    | Ok stories ->
        stories
        |> List.collect (fun (_, _, pages) -> (Evolve.ofPages pages).Characters.Values |> List.ofSeq)
        |> List.groupBy _.Name
        |> List.map (fun (name, characters) -> name, characters |> List.map Illustrate.looks |> List.distinct)

[<Tests>]
let tests =
    testList
        "checklist"
        [ test "every character text of the frozen set" {
              let characters = frozenCharacters ()

              Expect.equal
                  (characters |> List.map fst |> List.sort)
                  (frozen |> List.map fst |> List.sort)
                  "the 20 characters"

              for name, texts in characters do
                  Expect.equal texts.Length 1 $"{name} has one text"
                  let expected = frozen |> List.find (fst >> (=) name) |> snd
                  Expect.equal (Checklist.attributes texts.Head) expected name
          }

          test "portrait-only attributes of the frozen set (docs/evals.md rules 1-3)" {
              // Every attribute of the 20 texts that the rule tags, pinned by name; all others are page attributes.
              let tagged =
                  [ "Bram", [ "close-cropped grey beard"; "scar across his left eyebrow" ]
                    "Cave Dweller", [ "glowing eyes" ]
                    "Chapel Keeper", [ "eyes clouded by cataracts" ]
                    "Customs Official", [ "receding hairline"; "ink-stained fingers" ]
                    "Fenn", [ "long silver-blond hair"; "messy braid"; "ink-stained fingers" ]
                    "Hilde", [ "long auburn hair in two thick braids" ]
                    "Mira", [ "short copper-red hair"; "freckles"; "dagger at her belt" ]
                    "Pip", [ "shock of brown hair"; "longbow across his back" ]
                    "Ysolde", [ "close-cropped black hair"; "silver anchor pendant"; "mace at her hip" ] ]
                  |> Map.ofList

              for name, attributes in frozen do
                  let expected = tagged |> Map.tryFind name |> Option.defaultValue []
                  let found = attributes |> List.filter Checklist.portraitOnly
                  Expect.equal found expected $"{name}: the portrait-only attributes"
                  // A page still asks something about every character (Recognisable counts page attributes).
                  Expect.isGreaterThan (attributes.Length - found.Length) 0 $"{name}: a page attribute is left"
          }

          test "rule 10: what a long outer garment covers is not asked; a shorter garment keeps it (#114)" {
              Expect.equal
                  (Checklist.attributes "sea-grey robes over a chain shirt, a mace at her hip")
                  [ "sea-grey robes"; "mace at her hip" ]
                  "under robes: hidden"

              Expect.equal
                  (Checklist.attributes
                      "tall broad man in his forties, dented steel breastplate over a blue tunic, round wooden shield")
                  [ "broad man in his forties"; "dented steel breastplate"; "blue tunic"; "round wooden shield" ]
                  "Bram's blue tunic stays: a breastplate does not cover it"

              for garment in [ "robe"; "cloak"; "long coat"; "silk gown"; "black cassock"; "grey habit" ] do
                  Expect.equal
                      (Checklist.attributes $"{garment} over an iron shirt")
                      [ garment ]
                      $"{garment} hides what is under it"

              Expect.equal
                  (Checklist.attributes "green cloak over a leather jerkin with a hood")
                  [ "green cloak"; "hood" ]
                  "only the covered piece goes; what follows is split as before"

              Expect.equal
                  (Checklist.attributes "a lantern held over a map")
                  [ "lantern held"; "map" ]
                  "over after something that is not a garment: unchanged"
          }

          test "portrait-only: whole words, body and clothing stay on pages" {
              for attribute in
                  [ "woman"
                    "stocky dwarf woman"
                    "hunched back"
                    "string of beads"
                    "ring of keys is not it: ring"
                    "blue tunic"
                    "chain shirt"
                    "warhammer"
                    "short sword"
                    "map case"
                    "round shield bearing an anvil"
                    "matted grey fur"
                    "trembling hands" ] do
                  Expect.equal
                      (Checklist.portraitOnly attribute)
                      (attribute = "ring of keys is not it: ring")
                      $"'{attribute}'"

              for attribute in
                  [ "gold earring"
                    "silver ring"
                    "FRECKLES"
                    "mace at the hip"
                    "bow slung over one shoulder"
                    "knife sheathed in a boot"
                    "pouch on her belt"
                    "quiver on his back"
                    "grey moustache"
                    "dark eyes" ] do
                  Expect.isTrue (Checklist.portraitOnly attribute) $"'{attribute}'"
          }

          test "a size word that describes the body is dropped (docs/evals.md \"Size words\")" {
              for text, expected in
                  [ "tall woman", [ "woman" ]
                    "Tall woman", [ "woman" ]
                    "a very tall woman", [ "woman" ]
                    "massive, hunched silhouette", [ "hunched silhouette" ]
                    "tall broad man in his forties", [ "broad man in his forties" ]
                    "tall and broad man", [ "broad man" ]
                    "huge towering figure", [ "figure" ]
                    "tiny gnome", [ "gnome" ]
                    "a giant wolf", [ "wolf" ]
                    "small halfling woman, short copper-red hair", [ "halfling woman"; "short copper-red hair" ]
                    "enormous orc in a heavy coat", [ "orc"; "heavy coat" ]
                    // Build words stay: a picture shows them.
                    "stocky dwarf woman", [ "stocky dwarf woman" ]
                    "wiry young man", [ "wiry young man" ]
                    "thin, broad man", [ "thin"; "broad man" ] ] do
                  Expect.equal (Checklist.attributes text) expected text
          }

          test "a size word before a thing is not about the body and stays" {
              for text, expected in
                  [ "a man with a short sword", [ "man"; "short sword" ]
                    "a man, a short sword, a shortbow", [ "man"; "short sword"; "shortbow" ]
                    "short copper-red hair", [ "short copper-red hair" ]
                    "small leather pouch, tiny silver key", [ "small leather pouch"; "tiny silver key" ]
                    "stern woman, holding small things", [ "stern woman"; "holding small things" ]
                    "stern woman, small hands", [ "stern woman"; "small hands" ]
                    "a woman with a tall hat", [ "woman"; "tall hat" ]
                    // A size word that is not at the start is never touched.
                    "broad tall man", [ "broad tall man" ] ] do
                  Expect.equal (Checklist.attributes text) expected text
          }

          test "an intensifier alone is not a size word" {
              Expect.equal (Checklist.attributes "very old man") [ "very old man" ] "very"
              Expect.equal (Checklist.attributes "extremely thin woman") [ "extremely thin woman" ] "extremely"
              Expect.equal (Checklist.attributes "very tall, thin woman") [ "thin woman" ] "with a size word"
          }

          test "known limits: a figure or a frame that is a thing (docs/evals.md \"Size words\")" {
              // The head noun list cannot tell a person's figure from a carved one; the strip happens.
              Expect.equal (Checklist.attributes "tiny wooden figure") [ "wooden figure" ] "figure"
              // A body noun after a size word, nothing else: dropped whole, as a bare "frame" asks nothing.
              Expect.equal (Checklist.attributes "small frame") [] "frame"
              // "body" and "form" are not on the list: "small body" stays.
              Expect.equal (Checklist.attributes "small body") [ "small body" ] "body"
          }

          test "an attribute with nothing left after a size word is dropped" {
              Expect.equal (Checklist.attributes "huge, a red cloak") [ "red cloak" ] "a lone size word"
              Expect.equal (Checklist.attributes "massive frame, red cloak") [ "red cloak" ] "only a build noun"
              Expect.equal (Checklist.attributes "tall woman, a woman") [ "woman" ] "a repeat after the strip"
          }

          test "a smell is cut at its relative clause, adjectives joined across a comma" {
              Expect.equal
                  (Checklist.attributes "a figure in a heavy, dark cloak that smells of salt and rot")
                  [ "figure"; "heavy dark cloak" ]
                  "the cloak stays"
          }

          test "a smell or sound on its own is dropped" {
              Expect.equal
                  (Checklist.attributes "a tall man, a voice like gravel, red boots")
                  [ "man"; "red boots" ]
                  "voice"

              Expect.equal (Checklist.attributes "an old woman. Smells of smoke.") [ "old woman" ] "smell"
          }

          test "a comma before an article does not join" {
              Expect.equal
                  (Checklist.attributes "a mace at the hip, a silver pendant")
                  [ "mace at the hip"; "silver pendant" ]
                  "two attributes"
          }

          test "nouns ending in -ing are not poses" {
              Expect.equal
                  (Checklist.attributes "a sailor with an earring of gold, a string of beads, a ring of keys")
                  [ "sailor"; "earring of gold"; "string of beads"; "ring of keys" ]
                  "kept"
          }

          test "short 'and' phrases stay whole" {
              Expect.equal
                  (Checklist.attributes "salt and pepper beard, eyes wide and frantic")
                  [ "salt and pepper beard"; "eyes wide and frantic" ]
                  "kept"
          }

          test "at most eight, no repeats, nothing from an empty text" {
              let many = String.concat ", " [ for index in 1..12 -> $"red thing {index}" ]
              Expect.equal (Checklist.attributes many).Length Checklist.maxAttributes "capped"
              Expect.equal (Checklist.attributes "Green cloak, green cloak") [ "Green cloak" ] "repeat ignoring case"
              Expect.equal (Checklist.attributes "") [] "empty"
          }

          test "an -ing word before a noun is an adjective; as a verb it is a pose" {
              Expect.equal
                  (Checklist.attributes "tall man, flowing white robes, a staff, rowing silently through the fog")
                  [ "man"; "flowing white robes"; "staff" ]
                  "robes kept, rowing dropped"

              Expect.equal (Checklist.attributes "a ranger, waiting") [ "ranger" ] "a bare verb"
          }

          test "-ing words" {
              Expect.isTrue (Checklist.isIngWord "peering") "a verb"
              Expect.isFalse (Checklist.isIngWord "ring") "too short"
              Expect.isFalse (Checklist.isIngWord "clothing") "a noun"
          } ]
