/// One sentence of a round page told again (#400, docs/design/round-pages.md section 6): the sentence that tells a blow nobody
/// rolled (`ToldBlows`) gives its place to a new one. Code finds the old one and judges the new one; when in doubt the page
/// stays as it was written.
module RPGGen.Core.Mending

open System
open System.Text.RegularExpressions

/// Why a page keeps its old sentence.
type Refusal =
    /// The sentence is on the page more than once.
    | NotOnce
    /// Somebody says it, or it holds what somebody says.
    | Spoken
    /// What came back is not one plain sentence.
    | NotOneSentence
    /// It is code's own line, word for word.
    | CodesWords
    /// The page still tells a blow nobody rolled there.
    | StillTold
    /// The old sentence told a true blow, a wound, a fall or a death too, and the new one does not.
    | Loses of what: string

/// A round as its page is read against it.
type Round =
    {
        Before: World
        After: World
        Fight: Combat
        Rolls: RollResult list
        Actions: PlannedAction list
        /// The page's events.
        Events: Event list
    }

/// A blow to take off the page, and the sentence that tells it.
type Fault =
    { Blow: ToldBlows.ToldBlow
      Sentence: string }

let private breaks = Regex(@"(?<=[.!?]['’”""]?)\s+|\s*\n\s*\n\s*")

/// The sentences of a text with the place of each.
let private sentences (text: string) =
    let cuts = breaks.Matches text |> Seq.map (fun cut -> cut.Index, cut.Index + cut.Length) |> Seq.toList
    let starts = 0 :: List.map snd cuts
    let ends = List.map fst cuts @ [ text.Length ]

    List.zip starts ends
    |> List.filter (fun (start, finish) -> finish > start)
    |> List.map (fun (start, finish) -> start, text.Substring(start, finish - start))

let private quote = Regex(@"[""“”‘]|(?<!\w)'")

let private countOf (mark: char) (text: string) = text |> Seq.filter ((=) mark) |> Seq.length

/// Whether a place in the text is between a quote's opening and its close.
let private isWithinQuote (text: string) (at: int) =
    let earlier = text.Substring(0, at)
    countOf '"' earlier % 2 = 1 || countOf '“' earlier > countOf '”' earlier

let private timesIn (text: string) (sentence: string) = Regex.Matches(text, Regex.Escape sentence).Count

/// Words that tell a wound.
let private hurting =
    Cues.wholeWords
        [ @"wound\w*"
          @"blood\w*"
          @"bleed\w*"
          @"bled"
          @"hurt\w*"
          @"injur\w*"
          @"gash\w*"
          @"tore"
          @"torn"
          @"tear(?:s|ing)"
          @"bit"
          @"bit(?:es|ing|ten)"
          @"cut(?:s|ting)?"
          @"slic\w*"
          @"pierc\w*"
          @"pain\w*"
          @"agony"
          @"crush\w*"
          @"crunch\w*"
          @"crack\w*"
          @"shatter\w*"
          @"splinter\w*"
          @"stagger\w*"
          @"reel(?:s|ed|ing)"
          @"sank"
          @"sunk"
          @"flesh"
          @"ribs?"
          @"bones?"
          @"bruis\w*" ]

let private blowsOf (round: Round) read (text: string) : ToldBlows.ToldBlow list =
    read round.Before round.Fight round.Rolls round.Actions text

let private isIn (start: int) (sentence: string) (blow: ToldBlows.ToldBlow) =
    blow.At >= start && blow.At < start + sentence.Length

/// The first sentence of a page that tells a blow nobody rolled and can be told again; the refusal when none can; None when
/// the page tells no such blow.
let fault (round: Round) (page: string) : Result<Fault, Refusal> option =
    let placed = sentences page

    let judged (blow: ToldBlows.ToldBlow) =
        placed
        |> List.tryFind (fun (start, sentence) -> isIn start sentence blow)
        |> Option.map (fun (start, sentence) ->
            if quote.IsMatch sentence || isWithinQuote page start then Error Spoken
            elif timesIn page sentence <> 1 then Error NotOnce
            else Ok { Blow = blow; Sentence = sentence })

    let found = blowsOf round ToldBlows.find page |> List.choose judged

    found |> List.tryFind _.IsOk |> Option.orElse (List.tryHead found)

/// What the old sentence truly tells and the new one does not. `start`: where both stand.
let private lost (round: Round) (page: string) (mended: string) (start: int) (old: string) (fresh: string) =
    let strikers text sentence =
        blowsOf round ToldBlows.rolled text
        |> List.filter (isIn start sentence)
        |> List.map _.Who
        |> Set.ofList

    let losses = Losses.ofRound round.Before round.After round.Fight round.Events
    let missing text = Losses.untold round.After text losses |> List.map (fun (who, _) -> who.Id) |> Set.ofList

    // A wound told beside the false blow may be somebody's true one: it stays, with everyone hurt whom the sentence names.
    let hurt =
        round.Events
        |> List.choose (function
            | Damaged(who, amount, _, _, _) when amount > 0 -> round.After.Characters.TryFind who
            | _ -> None)
        |> List.distinct

    let names (sentence: string) (one: Character) = Cues.namesSomeone one.Name (Id.character one.Id) sentence

    if not (Set.isSubset (strikers page old) (strikers mended fresh)) then
        Some "a blow"
    elif
        not (Set.isSubset (missing mended) (missing page))
        || not (Set.isSubset (missing fresh) (missing old))
    then
        Some "who fell, died, gave up or ran"
    elif
        not hurt.IsEmpty
        && hurting.IsMatch old
        && not (hurting.IsMatch fresh && hurt |> List.forall (fun one -> not (names old one) || names fresh one))
    then
        Some "a wound"
    else
        None

/// The page with `fresh` in the place of the fault's sentence, or why it stays as it is. `lines`: code's own lines, which never
/// reach the page word for word.
let swap (round: Round) (lines: string list) (page: string) (fault: Fault) (fresh: string) : Result<string, Refusal> =
    let fresh = fresh.Trim()

    let isCodes =
        lines
        |> List.collect (sentences >> List.map snd)
        |> List.exists (fun line ->
            line.Split(' ').Length > 3 && fresh.Contains(line.TrimEnd('.'), StringComparison.OrdinalIgnoreCase))

    if timesIn page fault.Sentence <> 1 then
        Error NotOnce
    elif quote.IsMatch fresh then
        Error Spoken
    elif (sentences fresh).Length <> 1 || not (".!?".Contains fresh[fresh.Length - 1]) then
        Error NotOneSentence
    elif isCodes then
        Error CodesWords
    else
        let start = page.IndexOf(fault.Sentence, StringComparison.Ordinal)
        let mended = page.Remove(start, fault.Sentence.Length).Insert(start, fresh)
        let told = blowsOf round ToldBlows.find mended

        if told |> List.exists (isIn start fresh) || told.Length >= (blowsOf round ToldBlows.find page).Length then
            Error StillTold
        else
            match lost round page mended start fault.Sentence fresh with
            | Some what -> Error(Loses what)
            | None -> Ok mended
