# Answer words (#417)

A closed question's odds are read from the reply's first token (`Llm.firstWordOdds`). Gemma writes some words in pieces. A
piece of two letters or more is counted; a single letter is not, because it fits too many words. So EACH (E + ACH) reads as
no answer at all.

## The check

- `Engine/AnswerWords.fs` holds each word's first token, read from the model file's vocabulary and merges.
- Every question is checked just before it is asked, in play and in evals. A lost word, a word not in the table, or two
  answers that one token would count for stops the run at its first question.
- `AnswerWordsTests` needs no model. It reads every list of capital words in `src/`, so a new question is covered when it is
  written. Words that a question builds from names or numbers are listed in the test; one missing there is still caught
  when it is first asked.
- A new word: `dotnet fsi spikes/answer-tokens-417/tokens.fsx <model.gguf> WORD` prints its row. It loads no model. If the
  model changes, read every word again.

## Today's answers (24 Dec): all can be read

| Question | Answers, with the first token of a word in pieces |
|---|---|
| yes or no (quest, magic, cast, drink, offers, parting, plot, arc, set pieces, dangers, briefs, pictures, quiz) | YES, NO |
| does it need a roll | ROLL, NO |
| rest | LONG, SHORT, NO |
| whose thing | OWN, OTHER |
| contest | GRAPPLE (GR), PRONE (PR), PUSH, OTHER |
| whom to tend | 1 to 9, OTHER |
| who speaks | 1 to 9, 0 |
| enemy or not | ENEMY, NOT |
| how were they hurt | SLIP (SL), STRUCK (STR), FALL |
| a blow at | THING, SOMEONE (SOME) |
| sale | SELL, PAY, TRADE, UNCLEAR (UNC) |
| the payer's gear | HAND, KEEP, UNCLEAR (UNC) |
| has the party moved | YES, NO; GONE, PLANNED (PL); ONE, TWO, THREE, NEW |
| parting terms | FRIEND (FRI), STRANGER (STR), ENEMY |
| willing to join | READY, OPEN, BOUND |
| asked to join | YES, NO, CLAIM |
| quiz (Eval) | A, B |
| figures in a picture (Eval) | 0 to 9 |

Lost: CURE, EACH, EIGHT, GIVES, KEEPS, TOLD, TOWN.

## How sure is the table

Checked against replies on disk (about 1,160 saved files of odds and 168 recorded replies). Each word above that play or an
eval has asked held 0.97 or more of the odds at least once. EACH, GIVES, KEEPS, TOLD and TOWN never held more than about 0.01.
No saved reply tests THREE, the digits 5 to 9 or EIGHT: for them there is only the model file.

The table holds the word as the question writes it, in capitals. A model that answers in another case may split it
differently ("Pr" + "one"); the reader counts those too.
