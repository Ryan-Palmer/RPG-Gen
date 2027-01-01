// Character files from the articles of the private lore store (#636). Build RPGGen.Eval first.
//   dotnet fsi people.fsx <person.jsonl> <out folder> <characters folder> count
//   dotnet fsi people.fsx <person.jsonl> <out folder> <characters folder> trial <n>      n people, spread over long and short articles
//   dotnet fsi people.fsx <person.jsonl> <out folder> <characters folder> run <n>        up to n more, the longest articles first
// Code picks the people and takes name, pronouns and class. Gemma reads one article for the rest, and code checks what it wrote.
// It goes on where it stopped (log.jsonl), overwrites nothing, and stops at a file named "stop" in the out folder or when something
// else uses the card. No name belongs in this file.
#load "../refs.fsx"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Article =
    { Title: string
      Aliases: string list
      Summary: string
      Facts: Map<string, string>
      Categories: string list
      Text: string }

type ClassKey =
    | Barbarian
    | Bard
    | Cleric
    | Druid
    | Fighter
    | Monk
    | Paladin
    | Ranger
    | Rogue
    | Sorcerer
    | Warlock
    | Wizard

type Standing =
    | Beginner
    | Seasoned
    | Renowned

/// Gemma's answer, in the order it writes it. Whether the article gives a look is for code (`grounded`): asked for a word on it,
/// Gemma said "nothing told" of 20 clear looks in 20 before it wrote the look, and of 13 after.
type Reading =
    { Looks: string
      Concept: string
      Talk: string
      NearestClass: ClassKey
      Standing: Standing }

type Logged = { Title: string; Outcome: string; File: string option; Seconds: float; Tries: int; ClassFrom: string option }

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
          Looks = Text.oneLine reading.Looks
          Class = classKey
          Array = scores
          Plus2 = best[0]
          Plus1 = best[1]
          Skills = skills
          Expertise = skills |> List.truncate (Creation.expertiseCount classKey) }
      // An article may tell nothing of it.
      Talk = Some(Text.oneLine reading.Talk) |> Option.filter (fun talk -> talk.Length > 15 && not (talk.Contains("not told", StringComparison.OrdinalIgnoreCase)))
      Portrait = None }

/// A name the library's rules refuse is found before the model is asked.
let nameIsGood article =
    { Looks = "a look"; Concept = "a person"; Talk = "Plainly."; NearestClass = Fighter; Standing = Seasoned }
    |> card article "fighter"
    |> CharacterLibrary.problems
    |> List.isEmpty

let leastLook = 12
let withLook = articles |> List.filter (fun article -> lookWords article >= leastLook)
let people =
    withLook
    |> List.filter (fun article -> isOne article && not (isKept article) && nameIsGood article)
    |> List.sortByDescending _.Text.Length

// ---------- What Gemma reads and writes ----------

let rules =
    """You make a short card about one person of a fantasy world, from one article about them. The card is for a game in which the heroes may meet this person. Write only what the article says; where it says nothing, do not make it up. Write in your own words: never copy more than four words in a row from the article.

Looks: what a painter needs, in one phrase of 10 to 35 words: kind of being and build, about how old, hair, face, clothes. Only what can be seen. No name, no character, no past. If the article gives several looks, take the usual one in their prime. If it tells of no look, write "not told".
Concept: who they are, in one phrase of 10 to 30 words that starts with "a", "an" or "the": what they do or did in the world, where, and what they want or are like. What others know of them. Nothing that they hide or that the article calls a secret, no disguise given away (of a false priest who robs pilgrims, write the priest whom people see), no way they died, no dates, no game rules.
Talk: how they sound to a stranger, for whoever plays them: voice, temper, a habit of speech. Two or three very short sentences, at most 25 words in all, that fit their character in the article. Never what they did, and no quotation. For a made-up ferrywoman: "Short sentences, dry jokes. Calls everyone 'passenger'. Goes quiet when money is spoken of."
NearestClass: the class nearest to how they live or fight.
Standing: Beginner for somebody young or untried with no great deeds. Renowned for a ruler, a legend, a great mage, somebody known all over a land, or a power beyond common people. Seasoned for everybody else."""

let mostArticle = 14000

/// The sections that tell who somebody is come first; the rest as far as there is room.
let shown (article: Article) =
    let rank (heading: string) =
        if heading = "" then 0
        elif isLook heading then 1
        elif Regex.IsMatch(heading, "personality", any) then 2
        elif Regex.IsMatch(heading, "appendix|appearances|external|see also|reading|behind|notes", any) then 9
        elif Regex.IsMatch(heading, "activities|relation|possession|abilit", any) then 3
        else 4

    let text =
        sections article
        |> List.filter (fun (heading, _) -> rank heading < 9)
        |> List.sortBy (fst >> rank)
        |> List.map (fun (heading, words) -> if heading = "" then words else $"## {heading}\n{words}")
        |> String.concat "\n\n"

    if text.Length > mostArticle then text[.. mostArticle - 1] else text

let promptOf (article: Article) =
    let facts =
        [ "race"; "occupation"; "titles"; "age"; "class" ]
        |> List.choose (fun name -> fact name article |> Option.map (fun value -> $"{name}: {value}"))

    String.concat "\n" [ $"Article: {article.Title}"; yield! facts; $"Pronouns on the card: {pronouns article}"; ""; shown article ]

/// Six words in a row that the article has too.
let copied (article: Article) (text: string) =
    let runs words = words |> List.windowed 6 |> List.map (String.concat " ")
    let theirs = runs (wordsOf (article.Summary + "\n" + article.Text)) |> set
    runs (wordsOf text) |> List.tryFind theirs.Contains

/// How many telling words of a look the article's own looks section has: not the kind of being, the sex or the dress's plain words.
let grounded (article: Article) (looks: string) =
    let stems text = wordsOf text |> List.filter (fun word -> word.Length > 2) |> List.map (fun word -> word[.. min 4 (word.Length - 1)]) |> set
    let plainWords =
        stems ((fact "race" article |> Option.defaultValue "") + " human woman man female male the and who her his has was had not one person being elven dwarven wearing with around about long large small very that this their from have appears build clothes clothing told")
    let told = sections article |> List.filter (fst >> isLook) |> List.map snd |> String.concat "\n" |> stems
    Set.intersect (stems looks) told - plainWords |> Set.count

let leastGrounded = 2

let signs =
    [ "black|dark|raven|ebon|jet"; "white|pale|snow|ivory|silver|platinum|fair|light"; "red|crimson|scarlet|auburn|ginger|copper|rust"; "blond|gold|yellow|flaxen|fair|light|straw|honey|sand"
      "brown|chestnut|bronze|tan|hazel|dark|swarthy"; "gr[ae]y|silver|white|ash"; "green|emerald"; "blue|azure|sapphire"; "purple|violet|lavender|amethyst"
      "beard|whisker|goatee|stubble"; "moustache|mustache|whisker"; "scar"; "tattoo"; "bald|shaven|hairless|no hair"; "freckle"; "braid|plait"; "eye ?patch|one eye|one-eye" ]

let faults (article: Article) (reading: Reading) =
    let length name least most (text: string) =
        [ if text.Trim().Length < least then $"{name} is too short"
          if text.Trim().Length > most then $"{name} is longer than {most} characters" ]

    [ yield! length "Looks" 30 Creation.maxLine reading.Looks
      yield! length "Concept" 30 220 reading.Concept
      if reading.Talk.Length > 200 then "Talk is longer than 200 characters"
      for name, text in [ "Looks", reading.Looks; "Concept", reading.Concept; "Talk", reading.Talk ] do
          match copied article text with
          | Some run -> $"{name} copies \"{run}\" from the article: say it in other words"
          | None -> ()
      // A colour or a mark that the article does not have is made up.
      let article' = article.Summary + article.Text
      for sign in signs do
          if Regex.IsMatch(reading.Looks, $@"\b(?:{sign})", any) && not (Regex.IsMatch(article', $@"(?:{sign})", any)) then
              $"Looks tells of \"{sign.Split('|')[0]}\", which the article does not: leave it out"
      if Regex.IsMatch(reading.Concept + reading.Talk, @"\b\d{3,4}\b|\bDR\b|\bsecret(?:ly|s)?\b|\bdecepti|\blur(?:e|es|ing)\b|\bdisguise|\bpos(?:es|ing) as|\bpretend|\bhidden (?:agenda|identity)|\bfalse (?:name|identity)|\bspy\b|\bdouble agent|\barticle\b", any) then "the Concept or Talk speaks of a date, a secret, a false face or the article itself: tell only what people see" ]

let http = new HttpClient(Timeout = TimeSpan.FromMinutes 3.0)
let agent = Llm.agent (Llm.chatClient http Llm.defaults) "people" rules 0.4f
let schema = Schema.forType<Reading> Schema.Ids.Empty

/// Gemma's card, asked once more with what is wrong. Ok None: no look is given.
let read (article: Article) =
    let ask prompt =
        let reading, _, _ = (Llm.runJson<Reading> agent "person_card" schema prompt CancellationToken.None).Result
        reading |> Result.mapError List.singleton

    let prompt = promptOf article

    match ask prompt with
    | Error error -> 1, Error error
    | Ok reading when grounded article reading.Looks < leastGrounded -> 1, Ok None
    | Ok reading ->
        match faults article reading with
        | [] -> 1, Ok(Some reading)
        | wrong ->
            let wrongs = String.concat "\n- " wrong
            match ask $"{prompt}\n\nYour first card:\n{Json.serialize reading}\nWrong in it:\n- {wrongs}\nWrite the whole card again." with
            | Error error -> 2, Error error
            | Ok again ->
                match faults article again with
                | [] -> 2, Ok(Some again)
                | wrong -> 2, Error wrong

// ---------- The run ----------

let readable = JsonSerializerOptions(WriteIndented = true, Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

/// Never over a file that is there.
let write (article: Article) (reading: Reading) =
    let found = classOf article
    let character = card article (found |> Option.defaultValue ((string reading.NearestClass).ToLowerInvariant())) reading

    match CharacterLibrary.problems character with
    | [] ->
        let root = JsonNode.Parse(Json.serialize character).AsObject()
        if reading.Standing <> Beginner then root["Meet"] <- JsonValue.Create true
        let file = slug article.Title + ".json"
        use stream = new FileStream(Path.Combine(out, file), FileMode.CreateNew)
        stream.Write(Text.Encoding.UTF8.GetBytes(root.ToJsonString readable))
        Ok(file, (if found.IsSome then "facts" else "gemma"))
    | problems -> Error problems

/// The card is ours only while nobody else uses it: after a second of our own quiet its load is near nothing.
let isWanted () =
    Thread.Sleep 1000
    use smi = Process.Start(ProcessStartInfo("nvidia-smi", "--query-gpu=utilization.gpu --format=csv,noheader,nounits", RedirectStandardOutput = true))
    let load = smi.StandardOutput.ReadToEnd().Trim()
    match Int32.TryParse load with
    | true, load -> load > 40
    | _ -> true

let run (chosen: Article list) =
    Directory.CreateDirectory out |> ignore
    let started = Stopwatch.StartNew()

    let rec next (count: int) (left: Article list) =
        match left with
        | [] -> printfn "all done"
        | _ when File.Exists(Path.Combine(out, "stop")) -> printfn "stopped: the stop file is there"
        | _ when count % 5 = 0 && isWanted () -> printfn "stopped: something else uses the card"
        | article :: rest ->
            let clock = Stopwatch.StartNew()
            let tries, answer = read article

            let outcome, file, from =
                match answer with
                | Ok None -> "no look", None, None
                | Error wrong -> "refused: " + String.concat "; " wrong, None, None
                | Ok(Some reading) ->
                    match write article reading with
                    | Ok(file, from) -> "made", Some file, Some from
                    | Error problems -> "refused: " + String.concat "; " problems, None, None

            let logged = { Title = article.Title; Outcome = outcome; File = file; Seconds = Math.Round(clock.Elapsed.TotalSeconds, 1); Tries = tries; ClassFrom = from }
            File.AppendAllText(logPath, Json.serialize logged + "\n")
            next (count + 1) rest

    next 0 chosen
    let all = File.ReadLines logPath |> Seq.map (Json.deserialize<Logged> >> Result.defaultWith failwith) |> List.ofSeq
    printfn "%.0f s; in the log:" started.Elapsed.TotalSeconds
    for outcome, some in all |> List.groupBy (fun one -> one.Outcome.Split(':')[0]) do
        printfn "  %s %d, %.1f s each, %d asked twice" outcome some.Length (some |> List.averageBy _.Seconds) (some |> List.filter (fun one -> one.Tries = 2) |> List.length)

let done' =
    if File.Exists logPath then
        File.ReadLines logPath |> Seq.map (Json.deserialize<Logged> >> Result.defaultWith failwith >> _.Title) |> set
    else
        Set.empty

let left = people |> List.filter (fun article -> not (done'.Contains article.Title) && not (File.Exists(Path.Combine(out, slug article.Title + ".json"))))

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
| "trial" ->
    let wanted = int args[5]
    let part = wanted / 2
    let spread (some: Article list) = [ for index in 0 .. part - 1 -> some[index * some.Length / part] ]
    let long, short = left |> List.partition (fun article -> article.Text.Length >= 3000)
    run (spread long @ spread short)
| "run" -> run (left |> List.truncate (int args[5]))
| "one" ->
    // What is sent for the n-th person, and the raw answer. Writes nothing.
    let article = people[int args[5]]
    let _, raw, record = (Llm.runJson<Reading> agent "person_card" schema (promptOf article) CancellationToken.None).Result
    printfn "%s\n=====\n%s\n%A" ((promptOf article)[.. 1500]) raw record
| other -> failwith $"no such mode: {other}"
