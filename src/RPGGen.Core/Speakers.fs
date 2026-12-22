/// The quoted lines of a page and who may speak them (#46, docs/design/npc-voices.md), so a person outside the party
/// can speak in a voice of their own. The model picks the speaker of each quote from a closed list
/// (SideQuestions.askSpeakers); unsure is the narrator, who reads everything else: a line in the narrator's voice is
/// only plain, a line in another person's voice is wrong.
module RPGGen.Core.Speakers

open System.Text.RegularExpressions

/// A quoted line of the narration: where it is, its quotation marks included.
type Quote = { Start: int; Length: int }

let private quotation = Regex("[\"“][^\"“”]+[\"”]", RegexOptions.Compiled)
let private quoteMark = Regex("[\"“”]", RegexOptions.Compiled)

/// Speech ends in a stop, a comma or a dash; a word quoted for its own sake does not.
let private endsAsSpeech = Regex("[.,!?…—–-][\"”]$", RegexOptions.Compiled)

/// Everything the page has in quotation marks, spoken or not. None in a paragraph with a mark that has no pair: which
/// words are quoted is a guess there.
let quotations (narration: string) : Quote list =
    Regex.Matches(narration, @"[^\n]+")
    |> Seq.filter (fun paragraph -> quoteMark.Count paragraph.Value % 2 = 0)
    |> Seq.collect (fun paragraph ->
        quotation.Matches paragraph.Value
        |> Seq.map (fun quote ->
            { Start = paragraph.Index + quote.Index
              Length = quote.Length }))
    |> List.ofSeq

let text (narration: string) (quote: Quote) = narration.Substring(quote.Start, quote.Length)

/// The page's spoken lines.
let quotes (narration: string) : Quote list =
    quotations narration |> List.filter (text narration >> endsAsSpeech.IsMatch)

/// Creatures of the SRD that cannot talk (#253).
let private speechless = set [ "wolf"; "brown-bear"; "giant-rat"; "zombie"; "skeleton" ]

/// Everyone the players could see before the last page or after it (a person can come or go on the page itself), and
/// who can talk. People of one name count once: they share a voice.
let people (pages: Page list) : Character list =
    let presentAfter (pages: Page list) = Evolve.ofPages pages |> PlayersView.world pages |> PlayersView.present

    presentAfter pages @ presentAfter (List.truncate (pages.Length - 1) pages)
    |> List.filter (fun person -> person.StatBlock |> Option.forall (speechless.Contains >> not))
    |> List.distinctBy (fun person -> Names.nameKey person.Name)

/// The answer words of the speaker question: a number for each person, then 0 for anyone else. Not names: the odds are
/// read from the first token (Rulings.tendWords). None when there is nobody outside the party to give a voice to, or
/// more people than one digit holds: then the narrator reads the page.
let words (party: CharacterId list) (people: Character list) : (string * Character option) list option =
    if people.Length > 9 || people |> List.forall (fun person -> List.contains person.Id party) then
        None
    else
        Some((people |> List.mapi (fun index person -> string (index + 1), Some person)) @ [ "0", None ])

/// The person whose voice a quote gets, from the question's odds in each order: one outside the party whom every order
/// gives at least `Rulings.answerThreshold`. None: the narrator.
let verdict
    (party: CharacterId list)
    (words: (string * Character option) list)
    (odds: Map<string, float> option list)
    : Character option =
    Odds.verdict Rulings.answerThreshold (List.map fst words) odds
    |> Option.bind (fun word -> words |> List.find (fst >> (=) word) |> snd)
    |> Option.filter (fun person -> not (List.contains person.Id party))

let private pronoun =
    Regex(@"\b(?:(he|his|him)|(she|her))\b", RegexOptions.Compiled ||| RegexOptions.IgnoreCase)

/// "A man" or "A woman", when the words that follow the quote, up to the end of their sentence, call the speaker he or
/// she (`the Warden grunted, his voice low`): a look rarely says which, and a voice has to be one.
let sounds (narration: string) (quote: Quote) : string option =
    let following = Regex.Match(narration.Substring(quote.Start + quote.Length), "^[^.!?\"“”\n]*").Value
    let found = pronoun.Match following

    if not found.Success then None
    elif found.Groups[1].Success then Some "A man"
    else Some "A woman"
