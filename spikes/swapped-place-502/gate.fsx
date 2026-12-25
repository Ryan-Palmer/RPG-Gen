// #502: the trigger of docs/design/swapped-place.md section 3 (1) and a case. Loaded by the other scripts, after refs.fsx.
module Gate

open System
open RPGGen.Core

type Case =
    { Id: string
      Run: string
      Story: string
      Page: int
      Input: string
      Here: string
      HereIs: string
      There: string
      ThereIs: string
      Known: bool
      Narration: string }

let private small =
    set [ "the"; "and"; "for"; "our"; "his"; "her"; "their"; "its"; "this"; "that"; "some"; "any"; "with"; "from"; "into"; "onto"; "over"; "off"; "out"; "there"; "here"; "both"; "together"; "old"; "great"; "black" ]

let private words (text: string) =
    (Slug.ofName text).Split '-'
    |> Array.filter (fun word -> word.Length > 2 && not (small.Contains word))
    |> Array.map (fun word -> if word.EndsWith 's' then word.TrimEnd 's' else word)
    |> Set.ofArray

/// Does the place's name share a word with the player's line? Then nothing is asked.
let shares (line: string) (name: string) = not (Set.intersect (words line) (words name)).IsEmpty
