// Character files from the articles of the private lore store (#636). Build RPGGen.Eval first.
//   dotnet fsi people.fsx <person.jsonl> <out folder> <characters folder> count
//   dotnet fsi people.fsx <person.jsonl> <out folder> <characters folder> give <size> <batches>   the next people, longest articles first
//   dotnet fsi people.fsx <person.jsonl> <out folder> <characters folder> take <batch>            reads batches/<batch>.json
// Code picks the people and takes name, pronouns and class. A writer (Sonnet, one agent a batch; Gemma's were too flat) gets
// batches/<batch>.txt, which holds brief.md and the people, and writes <batch>.json (see `answers`). Code checks each card: a card with a
// fault goes back once in <batch>-again.txt, then is dropped. Overwrites nothing; log.jsonl says what became of everybody.
// No name belongs in this file.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Article =
    { Title: string
      Aliases: string list
      Summary: string
      Facts: Map<string, string>
      Categories: string list
      Text: string }

type Standing =
    | Beginner
    | Seasoned
    | Renowned

/// A writer's answer. No Looks: the article gives none. No Talk: it says nothing of how they sound.
type Reading =
    { Id: int
      Looks: string option
      Concept: string
      Talk: string option
      Class: string
      Standing: Standing }

/// Who is in a batch, by the numbers the writer sees.
type Asked = { Id: int; Title: string }

type Logged = { Title: string; Outcome: string; File: string option; Batch: string }

let args = fsi.CommandLineArgs
let out, library, mode = args[2], args[3], args[4]
let logPath = Path.Combine(out, "log.jsonl")
let any = RegexOptions.IgnoreCase

let articles =
    File.ReadLines args[1]
    |> Seq.map (fun line ->
        let root = JsonNode.Parse(line).AsObject()
        let text (name: string) = match root[name] with null -> "" | node -> string node

        { Title = text "Title"
          Aliases = [ for name in root["Aliases"].AsArray() -> string name ]
          Summary = text "Summary"
          Facts = Map [ for KeyValue(key, value) in root["Facts"].AsObject() -> key, string value ]
          Categories = [ for name in root["Categories"].AsArray() -> string name ]
          Text = text "Text" })
    |> List.ofSeq

// ---------- What code picks and takes ----------

/// The sections of an article: the heading ("" before the first) and its words.
let sections (article: Article) =
    Regex.Split(article.Text, @"^## ", RegexOptions.Multiline)
    |> Array.mapi (fun index part ->
        if index = 0 then "", part.Trim()
        else
            let parts = part.Split('\n', 2)
            parts[0].Trim(), (if parts.Length > 1 then parts[1].Trim() else ""))
    |> List.ofArray

let isLook (heading: string) = Regex.IsMatch(heading, @"\bdescription\b|^appearance\b", any)
let wordsOf (text: string) = [ for word in Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}]+") -> word.Value ]
let lookWords article = sections article |> List.filter (fst >> isLook) |> List.sumBy (snd >> wordsOf >> List.length)
let fact (name: string) (article: Article) = article.Facts.TryFind name |> Option.map _.Trim() |> Option.filter ((<>) "")
let isAnimal = Regex(@"\b(?:horse|pony|cat|dog|hound|tressym|raven|owl|wolf|bear|hawk|falcon|parrot|snake|rat|monkey|mule|griffon|hippogriff|pegasus)\b", any)
let isGroup = Regex(@"\b(?:family|brothers|sisters|twins|clan|members?)\b|\band\b", any)
/// A living body of one person, and no beast.
let isOne (article: Article) =
    (match fact "race" article with
     | Some race -> not (isAnimal.IsMatch race) || Regex.IsMatch(race, @"\bwere|human|elf", any)
     | None -> (fact "sex" article).IsSome)
    && not (isGroup.IsMatch article.Title)

let pronouns (article: Article) =
    match fact "gender" article |> Option.orElse (fact "sex" article) |> Option.map _.ToLowerInvariant() with
    | Some said when Regex.IsMatch(said, @"^(?:female|femin\w*)\b(?!\s*(?:or|and|/))") -> Pronouns.She
    | Some said when Regex.IsMatch(said, @"^(?:male|masculine)\b(?!\s*(?:or|and|/))") -> Pronouns.He
    | _ -> Pronouns.They

let classWords =
    [ "barbarian", "barbarian|berserker"
      "bard", "bard|skald"
      "druid", "druid"
      "monk", "monk"
      "paladin", "paladin|blackguard"
      "ranger", "ranger|scout|hunter"
      "warlock", "warlock"
      "sorcerer", "sorcerer|sorceress|wild mage"
      "wizard", "wizard|mage|archmage|necromancer|illusionist|enchanter|evoker|conjurer|abjurer|diviner|transmuter|invoker"
      "cleric", "cleric|priest|priestess|acolyte|crusader"
      "rogue", "rogue|thief|assassin|spy|swashbuckler|pirate|smuggler"
      "fighter", "fighter|warrior|knight|veteran|gladiator|soldier|cavalier|samurai" ]

/// The newest rules' class first; the first one named in it; then the article's own categories ("Wizards").
let classOf (article: Article) =
    let first (said: string) =
        classWords
        |> List.choose (fun (key, words) ->
            let found = Regex.Match(said, $@"\b(?:{words})s?\b", any)
            if found.Success then Some(found.Index, key) else None)
        |> List.sort
        |> List.tryHead
        |> Option.map snd

    [ "class5e"; "class4e"; "class35"; "class3e"; "class"; "class2e"; "class1e"; "occupation" ]
    |> List.tryPick (fun name -> fact name article |> Option.bind first)
    |> Option.orElseWith (fun () ->
        let all = article.Categories |> List.filter (fun name -> not (name.Contains " ")) |> List.choose first |> List.distinct
        match all with
        | [ one ] -> Some one
        | _ -> None)

let nameOf (article: Article) = Regex.Replace(article.Title, @"\s*\(.*\)$", "").Trim()
let plain (name: string) = String.concat "" (wordsOf name)

let slug (title: string) =
    let bare = title.Normalize Text.NormalizationForm.FormD |> String.filter (fun letter -> letter < '\u0080')
    String.concat "-" (wordsOf (bare.Replace("'", "")))

/// Names in the library's own files already, which are left alone.
let kept =
    fst (CharacterStore.list (CharacterStore.LibraryRoot library))
    |> List.map (fun kept -> plain kept.Character.Hero.Name)
    |> set

/// The library's names of one word, or of one word "of" somewhere.
let shortNames =
    fst (CharacterStore.list (CharacterStore.LibraryRoot library))
    |> List.map (fun kept -> Regex.Replace(kept.Character.Hero.Name, " of .*$", ""))
    |> List.filter (fun name -> not (name.Contains " "))
    |> List.map plain
    |> set

/// Theirs by the title, by another name, or by a name that opens the title ("Ann" for "Ann Smith", "Ann of the Hill" too).
let isKept (article: Article) =
    let opens = (nameOf article).Split(' ')[0] |> plain
    let inFull = nameOf article :: article.Aliases |> List.map plain
    inFull |> List.exists kept.Contains || (article.Text.Length >= 3000 && shortNames.Contains opens)

/// The Standard Array as the class likes it, and its first skills: these are for a hero, and nobody reads them here.
let card (article: Article) (classKey: string) (reading: Reading) : CharacterLibrary.LibraryCharacter =
    let data = Srd.classes |> List.find (fun data -> data.Key = classKey)
    let scores = (Creation.suggested classKey).Value
    let best = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ] |> List.sortByDescending (Sheet.score scores)
    let skills = data.SkillChoices |> List.truncate data.SkillCount

    { Hero =
        { Name = nameOf article
          Pronouns = Some(pronouns article)
          Concept = Text.oneLine reading.Concept
          Looks = reading.Looks |> Option.defaultValue "" |> Text.oneLine
          Class = classKey
          Array = scores
          Plus2 = best[0]
          Plus1 = best[1]
          Skills = skills
          Expertise = skills |> List.truncate (Creation.expertiseCount classKey) }
      Talk = reading.Talk |> Option.map Text.oneLine
      Portrait = None }

/// A name the library's rules refuse is found before the model is asked.
let nameIsGood article =
    { Id = 0; Looks = Some "a look"; Concept = "a person"; Talk = None; Class = "fighter"; Standing = Seasoned }
    |> card article "fighter"
    |> CharacterLibrary.problems
    |> List.isEmpty

let leastLook = 12
let withLook = articles |> List.filter (fun article -> lookWords article >= leastLook)
let people =
    withLook
    |> List.filter (fun article -> isOne article && not (isKept article) && nameIsGood article)
    |> List.sortByDescending _.Text.Length

// ---------- What the writer reads ----------

let brief = File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "brief.md"))

let shown (id: int) (article: Article) =
    let part most wanted =
        let text = sections article |> List.filter (fst >> wanted) |> List.map snd |> String.concat " " |> Text.oneLine
        if text.Length > most then text[.. most - 1] + "..." else text

    [ $"### {id} {article.Title}"
      for name in [ "race"; "sex"; "age"; "occupation" ] do
          match fact name article with
          | Some value -> $"{name}: {value}"
          | None -> ()
      $"pronouns: {pronouns article}"
      match classOf article with
      | Some key -> $"class: {key}"
      | None -> ()
      "who: " + part 500 ((=) "")
      "looks: " + part 1300 isLook
      "personality: " + part 600 (fun heading -> Regex.IsMatch(heading, "personality", any)) ]
    |> String.concat "\n"

/// Six words in a row that the article has too.
let copied (article: Article) (text: string) =
    let runs words = words |> List.windowed 6 |> List.map (String.concat " ")
    let theirs = runs (wordsOf (article.Summary + "\n" + article.Text)) |> set
    runs (wordsOf text) |> List.tryFind theirs.Contains

let signs =
    [ "black|dark|raven|ebon|jet"; "white|pale|snow|ivory|silver|platinum|fair|light"; "red|crimson|scarlet|auburn|ginger|copper|rust"; "blond|gold|yellow|flaxen|fair|light|straw|honey|sand"
      "brown|chestnut|bronze|tan|hazel|dark|swarthy"; "gr[ae]y|silver|white|ash"; "green|emerald"; "blue|azure|sapphire"; "purple|violet|lavender|amethyst"
      "beard|whisker|goatee|stubble"; "moustache|mustache|whisker"; "scar"; "tattoo"; "bald|shaven|hairless|no hair"; "freckle"; "braid|plait"; "eye ?patch|one eye|one-eye" ]

let faults (article: Article) (looks: string) (reading: Reading) =
    let talk = reading.Talk |> Option.defaultValue ""

    [ for name, least, text in [ "Looks", 30, looks; "Concept", 30, reading.Concept; "Talk", 0, talk ] do
          if text.Length < least then $"{name} is too short"
          if text.Length > Creation.maxLine then $"{name} is longer than {Creation.maxLine} characters"
          match copied article text with
          | Some run -> $"{name} copies \"{run}\" from the article: say it in other words"
          | None -> ()
      // A colour or a mark that the article does not have is made up.
      let article' = article.Summary + article.Text
      for sign in signs do
          if Regex.IsMatch(looks, $@"\b(?:{sign})", any) && not (Regex.IsMatch(article', $@"(?:{sign})", any)) then
              $"Looks tells of \"{sign.Split('|')[0]}\" or the like, which the article does not"
      if Regex.IsMatch(reading.Concept + " " + talk, @"\b\d{3,4}\b|\bDR\b|\bsecret(?:ly|s)?\b|\bdecepti|\bdisguise|\bpos(?:es|ing) as|\bpretend|\bhidden (?:agenda|identity)|\bfalse (?:name|identity)|\bspy\b|\bdouble agent|\barticle\b", any) then
          "the Concept or Talk speaks of a date, a secret, a false face or the article itself: tell only what people see"
      match pronouns article with
      | Pronouns.He when Regex.IsMatch(looks, @"\b(?:woman|girl|female)\b", any) -> "the pronouns are He, and Looks says a woman"
      | Pronouns.She when Regex.IsMatch(looks, @"\b(?:man|boy|male)\b", any) -> "the pronouns are She, and Looks says a man"
      | _ -> ()
      if Srd.classes |> List.forall (fun data -> data.Key <> reading.Class) then $"no such class: {reading.Class}" ]

// ---------- The run ----------

let readable = JsonSerializerOptions(WriteIndented = true, Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

/// Never over a file that is there.
let write (article: Article) (reading: Reading) =
    let character = card article (classOf article |> Option.defaultValue reading.Class) reading

    match CharacterLibrary.problems character with
    | [] ->
        let root = JsonNode.Parse(Json.serialize character).AsObject()
        if reading.Standing <> Beginner then root["Meet"] <- JsonValue.Create true
        let file = slug article.Title + ".json"
        use stream = new FileStream(Path.Combine(out, file), FileMode.CreateNew)
        stream.Write(Text.Encoding.UTF8.GetBytes(root.ToJsonString readable))
        Ok file
    | problems -> Error problems

let batches = Path.Combine(out, "batches")
let inBatches name = Path.Combine(batches, name)
/// A writer may write only in its own worktree, so its answers are there (git ignores the folder).
let answers = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", "worlds", "people-636", "batches")
let logged () = if File.Exists logPath then File.ReadLines logPath |> Seq.map (Json.deserialize<Logged> >> Result.defaultWith failwith) |> List.ofSeq else []

/// Never over a batch that is there.
let give (batch: string) (asked: (Asked * string) list) =
    Directory.CreateDirectory batches |> ignore
    use text = new StreamWriter(new FileStream(inBatches (batch + ".txt"), FileMode.CreateNew))
    text.Write(brief + "\n" + String.concat "\n\n" (asked |> List.map snd) + "\n")
    File.WriteAllText(inBatches (batch + ".ids"), Json.serialize (List.map fst asked))
    printfn "%s: %d people, %d letters" batch asked.Length (asked |> List.sumBy (snd >> String.length))

let take (batch: string) =
    let read name = File.ReadAllText(inBatches name)
    let asked: Asked list = read (batch + ".ids") |> Json.deserialize |> Result.defaultWith failwith
    let readings: Reading list = File.ReadAllText(Path.Combine(answers, batch + ".json")) |> Json.deserialize |> Result.defaultWith failwith
    let isLast = batch.EndsWith "-again"
    let log title outcome file = File.AppendAllText(logPath, Json.serialize { Title = title; Outcome = outcome; File = file; Batch = batch } + "\n")

    let back =
        [ for one in asked do
              let article = articles |> List.find (fun article -> article.Title = one.Title)
              let reading = readings |> List.tryFind (fun reading -> reading.Id = one.Id)

              let wrong =
                  match reading with
                  | None -> [ "no card was written" ]
                  | Some { Looks = None } ->
                      log one.Title "no look" None
                      []
                  | Some({ Looks = Some looks } as reading) ->
                      match faults article looks reading with
                      | [] ->
                          match write article reading with
                          | Ok file ->
                              log one.Title "made" (Some file)
                              []
                          | Error problems -> problems
                      | wrong -> wrong

              if not wrong.IsEmpty then
                  let wrongs = String.concat "; " wrong
                  if isLast then log one.Title ("dropped: " + wrongs) None
                  else one, $"{shown one.Id article}\nYOUR CARD: {Json.serialize reading}\nWRONG IN IT: {wrongs}" ]

    if not back.IsEmpty then give (batch + "-again") back
    for outcome, some in logged () |> List.groupBy (fun one -> one.Outcome.Split(':')[0]) do
        printfn "  %s %d" outcome some.Length

let given =
    if Directory.Exists batches then
        [ for file in Directory.GetFiles(batches, "*.ids") do
              yield! File.ReadAllText file |> Json.deserialize<Asked list> |> Result.defaultWith failwith |> List.map _.Title ]
        |> set
    else
        Set.empty

let left = people |> List.filter (fun article -> article.Text.Length >= 3000 && not (given.Contains article.Title))

match mode with
| "count" ->
    printfn "%d people in the store, %d with a looks section of %d words or more, %d of them one person with a usable name and not in the library" articles.Length withLook.Length leastLook people.Length
    for least in [ 3000; 2000; 1000; 0 ] do
        let some = people |> List.filter (fun article -> article.Text.Length >= least)
        printfn "  articles of %d letters or more: %d; class from the facts %d; pronouns She %d He %d They %d" least some.Length (some |> List.filter (classOf >> Option.isSome) |> List.length)
            (some |> List.filter (pronouns >> (=) Pronouns.She) |> List.length) (some |> List.filter (pronouns >> (=) Pronouns.He) |> List.length) (some |> List.filter (pronouns >> (=) Pronouns.They) |> List.length)
    let twice = people |> List.countBy (fun article -> slug article.Title) |> List.filter (fun (_, times) -> times > 1)
    printfn "file names used twice: %d; of the library's %d files: %d articles are theirs" twice.Length kept.Count (articles |> List.filter isKept |> List.length)
    let made = if Directory.Exists out then Directory.GetFiles(out, "*.json") |> List.ofArray else []
    let bad = made |> List.filter (File.ReadAllText >> CharacterFile.read >> Result.isError)
    printfn "made so far %d, of which the library's reader refuses %d; left to read %d" made.Length bad.Length left.Length
| "give" ->
    let before = given.Count
    for index, some in left |> List.truncate (int args[5] * int args[6]) |> List.chunkBySize (int args[5]) |> List.indexed do
        let first = before + index * int args[5]
        give $"b{first + 1:D4}" (some |> List.mapi (fun place article -> { Id = first + place + 1; Title = article.Title }, shown (first + place + 1) article))
| "take" -> take args[5]
| other -> failwith $"no such mode: {other}"
