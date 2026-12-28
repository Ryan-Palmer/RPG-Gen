/// The answer words of the closed questions (#417). A question's odds are read from the reply's first token, so a word
/// that the model writes in pieces may be lost: EACH is E + ACH, and a single letter is not counted. Every question is
/// checked here before it is asked (`Llm.firstWordOdds`), so a word nobody has looked up stops the run at once.
module RPGGen.Engine.AnswerWords

open System

/// Is `token`, the reply's first, the answer `word`? The whole word, or a piece of it at least two letters long ("RO" of
/// "ROLL"), whatever its case and spacing.
let isStartOf (word: string) (token: string) =
    let token = token.Trim().ToUpperInvariant()
    token <> "" && word.StartsWith token && (token = word || token.Length >= 2)

/// Words the model writes as one token. This table and the next come from the vocabulary of gemma-4-26B-A4B-it-QAT ("gemma4",
/// 262,144 tokens, 514,906 merges): read a new word with spikes/answer-tokens-417/tokens.fsx, which loads no model, and
/// read them all again if the model changes.
let private whole =
    "0 1 2 3 4 5 6 7 8 9 A ACT B BODY BOUND CLAIM CLEAR DAYS ENDED ENEMY EVERY FALL FALSE FIVE FOUR GENERAL GO GONE HAND HAS INN KEEP LONG NEAR NEW NO NONE \
     NOT ONE OPEN OTHER OWN PAY PERSON PUSH READY ROAD ROLL SELL SHORT SIX SLOW SMITH STOP THING THREE TRADE TWO YES \
     C D E F G H I J K L M N O P Q R S T U V"

/// Words the model writes in pieces, with the first piece. The last line's cannot be read: each was tried and lost, or
/// would be.
let private pieces =
    [ "ANIMAL", "AN"
      "APOTHECARY", "AP"
      "FRIEND", "FRI"
      "GRAPPLE", "GR"
      "NOTHING", "NOT"
      "PLANNED", "PL"
      "PRONE", "PR"
      "SEVEN", "SE"
      "SLIP", "SL"
      "SOMEONE", "SOME"
      "STAY", "ST"
      "STEPS", "STE"
      "STRANGER", "STR"
      "STREETS", "ST"
      "STRIKE", "ST"
      "STRUCK", "STR"
      "UNCLEAR", "UNC"
      "WALK", "WAL"
      "WEAK", "WE"
      yield! [ "CURE", "C"; "EACH", "E"; "EIGHT", "E"; "GIVES", "G"; "KEEPS", "K"; "TOLD", "T"; "TOWN", "T" ] ]

/// Each known word and the first token the model writes it with.
let firstTokens =
    Map.ofList ((whole.Split ' ' |> Array.toList |> List.map (fun word -> word, word)) @ pieces)

/// Why the odds of these answers cannot be read; empty when they can.
let problems (answers: string list) =
    [ for word in answers do
          match firstTokens.TryFind word with
          | None -> $"{word} is not in the table (AnswerWords.fs)"
          | Some first when not (isStartOf word first) -> $"{word} is lost: its first token is {first}"
          | Some first ->
              for other in answers do
                  if other <> word && isStartOf other first then
                      $"{word} starts with {first}, which also counts for {other}" ]

/// Stops at a question whose odds could not be read: a mistake in its words, never in a reply.
let check (answers: string list) =
    match problems answers with
    | [] -> ()
    | found -> invalidOp $"""answer words: {String.Join("; ", found)}"""
