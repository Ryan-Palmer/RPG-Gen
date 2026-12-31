// Odd files dropped in the character library: what the page is told of each (no model). dotnet fsi files.fsx <empty folder>
#load "../refs.fsx"
open System.IO
open System.Text
open RPGGen.Core
open RPGGen.Engine

let folder = fsi.CommandLineArgs[1]
Directory.CreateDirectory folder |> ignore
let good = """{ "Hero": { "Name": "Tamsin Reed", "Pronouns": "She", "Concept": "a ferrywoman", "Looks": "a broad woman, grey plait", "Class": "ranger",
 "Array": { "Str": 12, "Dex": 15, "Con": 13, "Int": 8, "Wis": 14, "Cha": 10 }, "Plus2": "Dexterity", "Plus1": "Wisdom",
 "Skills": ["Athletics", "Perception", "Survival"], "Expertise": [] }, "Talk": "Short." }"""
let odd =
    [ "good", good
      "class-capital", good.Replace("\"ranger\"", "\"Ranger\"")
      "name-null", good.Replace("\"Tamsin Reed\"", "null")
      "name-missing", good.Replace("\"Name\": \"Tamsin Reed\",", "")
      "concept-missing", good.Replace("\"Concept\": \"a ferrywoman\",", "")
      "concept-null", good.Replace("\"a ferrywoman\"", "null")
      "looks-null", good.Replace("\"a broad woman, grey plait\"", "null")
      "expertise-missing", good.Replace(", \"Expertise\": []", "")
      "skills-null", good.Replace("[\"Athletics\", \"Perception\", \"Survival\"]", "null")
      "skill-null-in", good.Replace("\"Survival\"", "null")
      "skill-words", good.Replace("\"Survival\"", "\"Animal Handling\"")
      "skill-lower", good.Replace("\"Survival\"", "\"survival\"")
      "class-null", good.Replace("\"ranger\"", "null")
      "array-missing", good.Replace(", \"Cha\": 10", "")
      "array-text", good.Replace("\"Str\": 12", "\"Str\": \"12\"")
      "score-huge", good.Replace("\"Str\": 12", "\"Str\": 99999999999")
      "pronoun-lower", good.Replace("\"She\"", "\"she\"")
      "pronoun-words", good.Replace("\"She\"", "\"she/her\"")
      "talk-null", good.Replace("\"Short.\"", "null")
      "talk-number", good.Replace("\"Short.\"", "7")
      "hero-null", """{ "Hero": null }"""
      "hero-bare", good.Substring(good.IndexOf "{ \"Name\"", good.IndexOf("}, \"Talk\"") + 1 - good.IndexOf "{ \"Name\"")
      "level-in", good.Replace("\"Class\"", "\"Level\": 5, \"Class\"")
      "empty", ""
      "null", "null"
      "list", $"[{good}]"
      "comma", good.Replace("\"Short.\" }", "\"Short.\", }")
      "comment", "// mine\n" + good
      "twice", good.Replace("\"Concept\"", "\"Name\": \"Other\", \"Concept\"")
      "lines", good.Replace("a ferrywoman", "a\\nferrywoman").Replace("Tamsin Reed", "Tamsin\\nReed")
      "a # b%20c", good ]
for name, text in odd do File.WriteAllText(Path.Combine(folder, name + ".json"), text)
File.WriteAllText(Path.Combine(folder, "utf16.json"), good, Encoding.Unicode)
File.WriteAllText(Path.Combine(folder, "bom.json"), good, UTF8Encoding true)
File.WriteAllBytes(Path.Combine(folder, "latin.json"), Encoding.Latin1.GetBytes(good.Replace("Tamsin", "Zoë")))
File.WriteAllText(Path.Combine(folder, "UPPER.JSON"), good)
try
    let kept, unread = CharacterStore.list (CharacterStore.LibraryRoot folder)
    for one in kept do printfn "%-18s READ  %A | %s" one.Id one.Character.Hero.Name (String.concat " ; " (CharacterLibrary.faults one.Character))
    for file in unread do printfn "%-18s UNREAD %s" file.File file.Reason
with error -> printfn "THE WHOLE LIBRARY FAILS: %O" error
