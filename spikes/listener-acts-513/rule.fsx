// #513: a rule in code, tried on labelled acts. No model. A rolled act of a hero whom the line only tells something is no act of theirs.
//   dotnet fsi spikes/listener-acts-513/rule.fsx <acts.json>    [{ Id, Input, Hero, Party, Rolled, Want: given|unasked|small }]
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"
#load "../refs.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine

type Labelled =
    { Id: string
      Input: string
      Hero: string
      Rolled: bool
      Want: string }

let any = RegexOptions.IgnoreCase ||| RegexOptions.CultureInvariant
let matches (pattern: string) (text: string) = Regex.IsMatch(text, pattern, any)

/// What is said asks for nothing: no question, no "you", and every sentence opens as a statement does.
let isStatement (said: string) =
    let sentences =
        Regex.Split(said, @"(?<=[.!?;])\s+")
        |> Array.map (fun sentence -> sentence.Trim(' ', '"', '“', '”', ','))
        |> Array.filter (fun sentence -> matches @"\w" sentence)

    sentences.Length > 0
    && not (said.Contains '?')
    && not (matches @"\b(?:you|your|yours|yourself|let['’]?s|please)\b" said)
    && sentences
       |> Array.head
       |> matches
           @"^(?:I|I['’]\w+|we|we['’]\w+|he|she|they|it|it['’]s|that|that['’]s|this|there|there['’]s|if|maybe|perhaps|my|our|the|nobody|somebody)\b"

let onlyTold (hero: string) (input: string) =
    let names = Cues.namingWords hero |> Seq.map Regex.Escape |> String.concat "|"
    let voice = Cues.outsideQuotes input
    let speech = Cues.insideQuotes input

    let opensClause =
        matches $@"(?:^\s*|[.!?;]\s*|,\s*|\b(?:and|then|but|while|as|with)\s+)(?:{names})\b(?!['’,])(?=\s+\w)" voice

    // "Tells Bram that ...", "says to Bram she ...": and not "tells Bram to", "asks Bram whether", "tells Bram what".
    let reported =
        Regex.Match(
            voice,
            $@"\b(?:tells?|reminds?|warns?|(?:\w+s|say|tell|whisper|mutter)(?:\s+(?:aloud|out|quietly|softly|flatly))?\s+to)\s+(?:{names})\b(?!['’])(?<rest>[^""“]*)",
            any
        )

    let addressed = $@"(?:^|[""“.!?]\s*)(?:{names}),|,\s*(?:{names})\s*[.!?,;""”]"

    let asksOutside =
        matches @"\b(?:asks?|signals?|gestures?|beckons?|orders?|begs?|motions?|urges?)\b" voice

    if opensClause || Cues.group.IsMatch voice || asksOutside then
        false
    elif speech <> "" && (reported.Success || matches addressed input) then
        isStatement (Regex.Replace(speech, $@",?\s*\b(?:{names})\b,?", " "))
    elif speech <> "" then
        false
    elif reported.Success then
        matches
            @"^,?\s*(?:[\w\s,]{0,25}\s)?(?:that|he|she|they|I|we|he['’]\w+|she['’]\w+|I['’]\w+|about|there|there['’]?s|nobody|it)\b"
            reported.Groups["rest"].Value
        && not (
            matches @"^,?\s*(?:to|not to|if|whether|what|which|who|why|how|where|when)\b" reported.Groups["rest"].Value
        )
        && not (matches @"\bhad better\b|\bshould\b|\bmust\b" reported.Groups["rest"].Value)
    elif matches addressed input then
        isStatement (Regex.Replace(input, $@",?\s*\b(?:{names})\b,?", " "))
    else
        false

let acts =
    File.ReadAllText fsi.CommandLineArgs[1]
    |> Json.deserialize<Labelled list>
    |> Result.defaultWith failwith

for want, group in acts |> List.filter _.Rolled |> List.groupBy _.Want do
    let caught = group |> List.filter (fun act -> onlyTold act.Hero act.Input)
    printfn $"\n{want}: {caught.Length} of {group.Length} rolled acts would go"

    for act in caught do
        printfn $"  - {act.Id} [{act.Hero}] {act.Input}"

    if want = "unasked" then
        for act in group |> List.except caught do
            printfn $"  kept {act.Id} [{act.Hero}] {act.Input}"
