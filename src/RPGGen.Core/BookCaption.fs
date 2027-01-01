/// A page's summary as the book keeps it (docs/design/book-notes.md): under the picture, in the Journal, in "Previously" and in
/// the bound book. Code adds sentences to a summary so that later pages are told right; some of them are notes to the
/// storyteller. `Page.Summary` keeps them all, for the storyteller and the DM screen.
module RPGGen.Core.BookCaption

open System.Text.RegularExpressions

/// What code may put after a sight that is told a second time: news, which stays.
let private news =
    @"[^.]* does not take the job for done yet\.|The job is not done yet\.|[^.]* waits at [^.]* and is too far off to come into this fight\.|[^.]* told the party of a job:|[^.]* has still to be told\.|The job for [^.:]* is done: |[^.]* is dead\.|(?:In plain view there|The look finds this): |$"

/// Each note, and what the book has for it. A new sentence of code's that is a note belongs here, and in `BookCaptionTests`.
let private notes =
    [ // `JobVisit.told`: a second time a sight is no news; the first time the sight itself is the book's.
      $@"\bStill in plain view: .*?(?= (?:{news})|$)", ""
      @"\b(In plain view there|The look finds this): ", ""
      // `JobStory.missing`
      @"\bIt is not plain that [^.]*\.", ""
      // `OnlyAsks.nothingYet`, `HandIn.told`
      @"\bNothing is bought yet(: no coin is paid, and nothing changes hands)?\.", ""
      @"\bThe reward is one sum for the whole party, and they share it between them\.", ""
      // `Pipeline`: a night that nobody can sleep yet; `PartyMove.overRoad`
      @"\bBut nobody gets a night's sleep: it is too soon after the last one\.", "Nobody gets a night's sleep."
      @"(\bThey have not set out for [^:.]* yet): it is [^.]* on foot\.", "$1."
      // `PotionKept.told`, `PaidAgain.told`, and the same on a page that tells more
      @"\bThe heroes do what the player wrote, and no more: no potion is used, and nobody is healed\.",
      "No potion is used, and nobody is healed."
      @"\bThe heroes speak of their reward\. It was paid before and they have it already: nobody hands over any coin now\.",
      "The heroes speak of their reward, which was paid before."
      @"\bBut nobody hands over any coin: the reward was paid before\.", "The reward was paid before."
      @"\bBut no potion is used: it stays closed where it was, and it heals nobody\.", "No potion is used."
      @"\bBut the gold is not enough: that deal is not made, and what it was for is not handed over\.",
      "The gold is not enough."
      // `TypedDeal`, `Sales`
      @"\bNo deal is made: no thing and no gold changes hands\.", "No deal is made."
      @"( does not buy it): [^.]*, and no gold is paid\.", "$1."
      @"\bNothing is sold, and no gold changes hands\.", "Nothing is sold."
      // `PageLimit`, `TypedDeal`, `Sales`: the ends that hold the storyteller to a sum
      @"\bThe party is left with no more coin and treasure than before\.", ""
      @"(\b(?:gold|treasure|coin|silver|copper)\b[^.]*?), and no (?:more|(?:larger|other) sum(?: is paid)?)\.", "$1."
      // `ShutWays.turnedBack`
      @" All of them are still at [^.]* when the page ends\.", ""
      // `QuestTerms`, `PartyMove`, `TermsStep`
      @"( pays nothing(?: for it)?| do not get there) on this page\.", "$1."
      @"(\bNothing here heals [^:.]*): the wounds are as they were\.", "$1." ]
    |> List.map (fun (note, kept) ->
        Regex(note, RegexOptions.CultureInvariant ||| RegexOptions.Singleline ||| RegexOptions.Compiled), kept)

/// The summary without code's notes. What the model wrote stays as it is.
let ofSummary (summary: string) : string =
    let kept =
        notes |> List.fold (fun (text: string) (note, instead) -> note.Replace(text, instead)) summary

    if kept = summary then summary else Regex.Replace(kept, @"\s+", " ").Trim()
