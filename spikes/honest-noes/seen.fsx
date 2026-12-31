open System.IO
open System.Text.Json
open System.Text.RegularExpressions
// What the player reads of the rows of replay.fsx, by group. No model.
//   dotnet fsi spikes/honest-noes/seen.fsx <full path of the rows>
let args = fsi.CommandLineArgs
let rows = [ for line in File.ReadAllLines(args[1]) -> JsonDocument.Parse(line).RootElement ]
let noes (row: JsonElement) (name: string) = [ for x in row.GetProperty(name).EnumerateArray() -> x[0].GetString(), x[1].GetString(), x[2].GetString() ]
let text (row: JsonElement) (name: string) = row.GetProperty(name).ToString()
let words (value: string) = Regex.Matches(value.ToLowerInvariant(), @"\p{L}{2,}") |> Seq.map _.Value.TrimEnd('s') |> Seq.except [ "the"; "of" ] |> Set.ofSeq
let honest (folder: string) = not (Regex.IsMatch(folder, "hunt|exploit|593-again|593-pilot|coin"))
let idOf (who: string) = who.Replace("CharacterId ", "").Trim('"')
let unasked (row: JsonElement) (who: string) (why: string) =
    why = "only the party acts on the player's word"
    && Set.isEmpty (Set.intersect (words ((idOf who).Replace('-', ' '))) (words (text row "Input")))
let partyOf (row: JsonElement) =
    match row.TryGetProperty "Party" with
    | true, p -> [ for x in p.EnumerateArray() -> idOf (x.GetString()) ]
    | _ -> []
let shown =
    [ for row in rows do
          for kind, who, why in noes row "Now" do
              if kind <> "rejected" && not (unasked row who why) then
                  let was = noes row "Was" |> List.exists (fun (_, w, y) -> w = who && y = why)
                  yield {| Row = row; Kind = kind; Who = idOf who; Why = why; Party = List.contains (idOf who) (partyOf row); Was = was |} ]
let generic (why: string) =
    Regex.Replace(why, @"\d+", "N")
    |> fun w -> Regex.Replace(w, @"^.* has no .*$", "X has no Y")
    |> fun w -> Regex.Replace(w, @"^only magic .*", "only magic could do that")
    |> fun w -> Regex.Replace(w, @"^.* is (dead|not here)$", "X is $1")
    |> fun w -> Regex.Replace(w, @"^.* cannot act right now$", "X cannot act right now")
    |> fun w -> Regex.Replace(w, @"^no .* (cast|used): .*(nobody here|is not here|is dead|not hurt|does not know|will not).*$", "no spell/power: $2")
    |> fun w -> Regex.Replace(w, @"^.* will not attack .*$", "will not attack a companion")
    |> fun w -> Regex.Replace(w, @"^no attack is made.*$", "no attack is made: nobody here is its target")
printfn "rows %d; shown noes %d on %d pages; new-only %d" rows.Length shown.Length (shown |> List.map (fun x -> text x.Row "Folder", text x.Row "Page") |> List.distinct |> List.length) (shown |> List.filter (fun x -> not x.Was) |> List.length)
printfn "%4s %6s %6s %6s %5s  %s" "all" "honest" "party" "solid" "fight" "group"
for (kind, why), hits in shown |> List.groupBy (fun x -> x.Kind, generic x.Why) |> List.sortByDescending (snd >> List.length) do
    let count f = hits |> List.filter f |> List.length
    printfn "%4d %6d %6d %6d %5d  %s | %s" hits.Length (count (fun x -> honest (text x.Row "Folder"))) (count _.Party) (count _.Was) (count (fun x -> x.Row.GetProperty("Fight").GetBoolean())) kind why
let off = [ for r in rows do for o in r.GetProperty("Off").EnumerateArray() -> o.ToString() ]
printfn "off %A" (off |> List.countBy (fun o -> o.Split([|' '; ':'|])[0]))
