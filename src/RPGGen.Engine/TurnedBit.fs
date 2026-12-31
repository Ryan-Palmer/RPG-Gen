/// One bit turned in a line of a story's file, as a fault of the memory leaves it (#599). Where it lands in the name of a field or a
/// case, the line is JSON still and does not read, just as a line of another build (OtherBuilds). What tells them apart: with the one
/// bit turned back, the line reads. No line of another build does that.
module RPGGen.Engine.TurnedBit

open System
open System.Text.RegularExpressions

let private strings = Regex("\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.Compiled)

/// The names of fields and cases are no longer than this. Longer strings are words of the story: they read whatever they say.
let private longestName = 40

let private namesOf (line: string) =
    strings.Matches line
    |> Seq.map (fun found -> found.Groups[1])
    |> Seq.filter (fun name -> name.Length > 0 && name.Length <= longestName)

/// The line as it was, if one letter with one bit turned back makes it read, and only one does. `isKnown`: whether a line may have
/// this name (OtherBuilds.names): no other is tried, so a line of another build costs next to nothing. `why`: what the reader said of the
/// line, which mostly has the name in it, as it is or as it was: such names are tried first. Names that another line of the
/// file (`others`) has, or that a line may have, are whole and not tried.
let mend
    (isKnown: string -> bool)
    (reads: string -> bool)
    (why: string)
    (others: string list)
    (line: string)
    : string option =
    let had = others |> Seq.collect namesOf |> Seq.map _.Value |> Set.ofSeq

    let turnedBack (name: Group) =
        [ for at in 0 .. name.Length - 1 do
              for bit in 0..6 do
                  let letter = char (int name.Value[at] ^^^ (1 <<< bit))

                  if Char.IsAsciiLetterOrDigit letter then
                      name.Value.Substring(0, at) + string letter + name.Value.Substring(at + 1) ]
        |> List.filter isKnown

    namesOf line
    |> Seq.filter (fun name -> not (had.Contains name.Value || isKnown name.Value))
    |> Seq.map (fun name -> name, turnedBack name)
    |> Seq.sortBy (fun (name, before) -> not (name.Value :: before |> List.exists why.Contains))
    |> Seq.tryPick (fun (name, before) ->
        before
        |> List.map (fun was -> line.Remove(name.Index, name.Length).Insert(name.Index, was))
        |> List.filter reads
        |> function
            | [] -> None
            | mended -> Some mended)
    |> Option.bind List.tryExactlyOne
