/// A proof (#380, docs/design/earned-shown.md): what the party can find for themselves that shows a truth they have earned,
/// where nobody is there to tell it. Not in play yet: step P asks whether the model can write one.
module RPGGen.Core.Proofs

open System
open System.Text.RegularExpressions

type ProofKind =
    /// The thing itself, or what is left of it.
    | Thing
    /// Words that somebody left, quoted.
    | Writing
    /// It happens in sight.
    | Act

/// The writer's answer. `Where` is the place, one of its things, or `nowhere`.
type Proof =
    { Where: string
      Kind: ProofKind
      Shows: string }

/// What the writer may know of the moment. Names, since a proof is words on a page.
type Moment =
    {
        Truth: string
        Clues: string list
        Genre: string
        Tone: string
        Place: string
        /// The things that lie there: none of the party's.
        Things: string list
        Heroes: string list
        /// Who is there and cannot talk, or is no company.
        Here: string list
        Away: string list
        Input: string
        Narration: string
    }

/// The answer when nothing there could show the truth.
let nowhere = "none"

/// Where a proof can be.
let places (moment: Moment) = moment.Place :: moment.Things @ [ nowhere ] |> List.distinct

let private longest = 60

let private names (text: string) (name: string) =
    Regex.IsMatch(text, $@"\b{Regex.Escape name}\b", RegexOptions.IgnoreCase)

/// What code refuses in a proof, in words for the writer.
let problem (moment: Moment) (proof: Proof) =
    let runs = Copies.runsBeside (moment.Place :: moment.Things @ moment.Heroes @ moment.Here @ moment.Away)

    let shown = runs proof.Shows
    let copies (text: string) = not (Set.intersect shown (runs text)).IsEmpty

    if String.IsNullOrWhiteSpace proof.Shows then
        Some "it was empty"
    elif Regex.Count(proof.Shows, @"\w+") > longest then
        Some "it was too long: two sentences at most"
    elif moment.Heroes |> List.exists (names proof.Shows) then
        Some "it named one of the heroes"
    elif proof.Kind = Act && moment.Away |> List.exists (names proof.Shows) then
        Some "it brought in somebody who is not there"
    elif moment.Clues |> List.exists copies then
        Some "it repeated a clue"
    elif proof.Kind <> Writing && copies moment.Truth then
        Some "it stated the truth instead of showing it"
    else
        None
