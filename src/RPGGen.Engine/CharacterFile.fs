/// A character's file as a person may write it by hand (#330, #582): what is plain is taken as it is meant, and what cannot
/// be read is told in the player's words, with its line. The app's own files are read the same way.
module RPGGen.Engine.CharacterFile

open System
open System.Text
open System.Text.Json
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Core.CharacterLibrary

/// Trailing commas and comments are a hand's; neither changes what is said.
let private lenient =
    JsonDocumentOptions(AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip)

/// "Sleight of Hand" and "sleightofhand": the letters alone.
let private letters (text: string) = text.ToLowerInvariant() |> String.filter Char.IsLetter

/// The file's text. One saved in the old Windows encoding is no UTF-8 as soon as it has an accent.
let textOf (bytes: byte[]) =
    let isUtf16 =
        bytes.Length >= 2
        && (bytes[0], bytes[1]) |> fun mark -> mark = (0xFFuy, 0xFEuy) || mark = (0xFEuy, 0xFFuy)

    let text =
        if isUtf16 then
            (if bytes[0] = 0xFFuy then Encoding.Unicode else Encoding.BigEndianUnicode).GetString bytes
        else
            try
                UTF8Encoding(false, true).GetString bytes
            with :? DecoderFallbackException ->
                // Windows-1252, which has a curly apostrophe where Latin1 has nothing.
                CodePagesEncodingProvider.Instance.GetEncoding 1252
                |> Option.ofObj
                |> Option.defaultValue Encoding.Latin1
                |> _.GetString(bytes)

    text.TrimStart '\uFEFF'

/// The first line with `sought` in it from the line of `field` on, for a reason: "line 4: ", or nothing. Comments do not count.
let private atIn (text: string) (field: string) (sought: string) =
    let has (words: string) (_: int, line: string) = line.Contains(words, StringComparison.OrdinalIgnoreCase)

    text.Split '\n'
    |> Array.indexed
    |> Array.filter (fun (_, line) -> not (line.TrimStart().StartsWith "//"))
    |> Array.skipWhile (has field >> not)
    |> Array.tryFind (has sought)
    |> Option.map (fun (index, _) -> $"line {index + 1}: ")
    |> Option.defaultValue ""

let private at (text: string) (sought: string) = atIn text sought sought

let private field (name: string) (from: JsonElement) : JsonElement option =
    let named =
        from.EnumerateObject()
        |> Seq.filter (fun one ->
            String.Equals(one.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)
            && one.Value.ValueKind <> JsonValueKind.Null)
        |> Seq.toList

    // The name as the app writes it before one like it.
    named
    |> List.tryFindBack (fun one -> one.Name = name)
    |> Option.orElse (List.tryLast named)
    |> Option.map _.Value

let private abilities = [ Strength; Dexterity; Constitution; Intelligence; Wisdom; Charisma ]

/// "Dexterity", "dex": the ability.
let private abilityOf (words: string) =
    abilities
    |> List.tryFind (fun ability ->
        let whole = letters (string ability)
        letters words = whole || letters words = whole.Substring(0, 3))

let private pronounsOf (words: string) =
    match letters words with
    | "she"
    | "her"
    | "sheher"
    | "shehers"
    | "sheherhers" -> Some Pronouns.She
    | "he"
    | "him"
    | "hehim"
    | "hehis"
    | "hehimhis" -> Some Pronouns.He
    | "they"
    | "them"
    | "theythem"
    | "theytheir"
    | "theythemtheirs" -> Some Pronouns.They
    | "it"
    | "its"
    | "itits" -> Some Pronouns.It
    | _ -> None

/// `isToMeet`: somebody to meet, who needs no class, scores or skills (#635).
let private hero (isToMeet: bool) (text: string) (from: JsonElement) : Validation<Creation.PcChoice, string> =
    let line name = at text $"\"{name}\""

    /// The words of a field; none when it is not there.
    let words (name: string) =
        match field name from with
        | None -> Ok None
        | Some value when value.ValueKind = JsonValueKind.String -> Ok(Some(nonNull (value.GetString())))
        | Some _ -> Error [ $"{line name}{name} is words between quotation marks" ]

    let needed (name: string) (what: string) =
        words name |> Result.bind (Result.requireSome [ $"there is no \"{name}\": {what}" ])

    /// Every one of a list that `read` knows.
    let several (name: string) (what: string) (read: string -> 'a option) =
        match field name from with
        | None -> Ok []
        | Some value when value.ValueKind = JsonValueKind.Array ->
            value.EnumerateArray()
            |> Seq.toList
            |> List.traverseResultM (fun one ->
                match one.ValueKind with
                | JsonValueKind.String ->
                    let said = nonNull (one.GetString())
                    let line = atIn text $"\"{name}\"" $"\"{said}\""
                    read said |> Result.requireSome [ $"{line}\"{said}\" is no {what}" ]
                | _ -> Error [ $"{line name}{name} is a list of words" ])
        | Some _ -> Error [ $"{line name}{name} is a list: [ ... ]" ]

    let skill (said: string) = Srd.allSkills |> List.tryFind (fun one -> letters (string one) = letters said)

    let ability (name: string) =
        needed name "say the ability it goes to"
        |> Result.bind (fun said ->
            abilityOf said
            |> Result.requireSome [ $"{line name}\"{said}\" is no ability; one is \"Dexterity\"" ])

    let hasNoSheet =
        isToMeet
        && match words "Class" with
           | Ok said -> String.IsNullOrWhiteSpace(Option.defaultValue "" said)
           | Error _ -> false

    /// What a sheet needs, or nothing for somebody without one.
    let ofSheet (nothing: 'a) (read: unit -> Result<'a, string list>) = if hasNoSheet then Ok nothing else read ()

    let arrayLine, pronounsLine = line "Array", line "Pronouns"

    let scores () =
        match field "Array" from with
        | Some value when value.ValueKind = JsonValueKind.Object ->
            abilities
            |> List.traverseValidationA (fun ability ->
                let short = (string ability).Substring(0, 3)

                value.EnumerateObject()
                |> Seq.filter (fun one -> abilityOf one.Name = Some ability)
                |> Seq.map _.Value
                |> Seq.tryLast
                |> Result.requireSome [ $"{arrayLine}the Array has no {short}" ]
                |> Result.bind (fun score ->
                    match score.ValueKind, Int32.TryParse(score.ToString()) with
                    | (JsonValueKind.Number | JsonValueKind.String), (true, number) -> Ok(ability, number)
                    | _ -> Error [ $"{arrayLine}{short} is a whole number" ]))
            |> Result.map (
                List.fold
                    (fun scores (ability, number) -> Sheet.increase ability number scores)
                    { Str = 0
                      Dex = 0
                      Con = 0
                      Int = 0
                      Wis = 0
                      Cha = 0 }
            )
        | Some _ -> Error [ $"{arrayLine}the Array is a score for each ability: {{ \"Str\": 15, ... }}" ]
        | None -> Error [ "there is no \"Array\": the six scores" ]

    validation {
        let! name = needed "Name" "who is it?"

        and! pronouns =
            words "Pronouns"
            |> Result.bind (function
                | None -> Ok None
                | Some said when said.Trim() = "" -> Ok None
                | Some said ->
                    pronounsOf said
                    |> Option.map Some
                    |> Result.requireSome [ $"{pronounsLine}\"{said}\" is none of she, he, they and it" ])
        // The form tells of a blank one, where it can be mended.
        and! concept = words "Concept"
        and! looks = words "Looks"
        and! className = ofSheet "" (fun () -> needed "Class" "one is \"ranger\"")

        and! scores =
            ofSheet
                { Str = 10
                  Dex = 10
                  Con = 10
                  Int = 10
                  Wis = 10
                  Cha = 10 }
                scores

        and! plus2 = ofSheet Strength (fun () -> ability "Plus2")
        and! plus1 = ofSheet Constitution (fun () -> ability "Plus1")
        and! skills = ofSheet [] (fun () -> several "Skills" "skill; one is \"Perception\"" skill)
        and! expertise = ofSheet [] (fun () -> several "Expertise" "skill; one is \"Perception\"" skill)

        let key =
            Srd.classes |> List.tryFind (fun data -> letters data.Name = letters className) |> Option.map _.Key

        return
            { Name = name
              Pronouns = pronouns
              Concept = concept |> Option.defaultValue ""
              Looks = looks |> Option.defaultValue ""
              Class = key |> Option.defaultValue className
              Array = scores
              Plus2 = plus2
              Plus1 = plus1
              Skills = skills
              Expertise = expertise }
    }

let private character (text: string) (root: JsonElement) : Validation<LibraryCharacter, string> =
    match root.ValueKind with
    | JsonValueKind.Object ->
        // The hero alone, without the braces around them.
        match field "Hero" root |> Option.orElse (field "Name" root |> Option.map (fun _ -> root)) with
        | Some value when value.ValueKind = JsonValueKind.Object ->
            let meet =
                match field "Meet" root with
                | None -> Ok None
                | Some value when value.ValueKind = JsonValueKind.True -> Ok(Some true)
                | Some value when value.ValueKind = JsonValueKind.False -> Ok None
                | Some _ ->
                    let line = at text "\"Meet\""
                    Error [ $"{line}Meet is true or false, without quotation marks" ]

            let words (name: string) =
                match field name root with
                | None -> Ok None
                | Some value when value.ValueKind = JsonValueKind.String -> Ok(Some(nonNull (value.GetString())))
                | Some _ ->
                    let line = at text $"\"{name}\""
                    Error [ $"{line}{name} is words between quotation marks" ]

            validation {
                let! hero = hero (meet = Ok(Some true)) text value
                and! meet = meet

                and! talk = words "Talk"
                and! voice = words "Voice"

                return
                    { Hero = hero
                      Talk = talk
                      Voice = voice
                      Meet = meet
                      // The app's own record: a broken one costs the picture alone.
                      Portrait =
                        field "Portrait" root
                        |> Option.bind (_.GetRawText() >> Json.deserialize<Likeness> >> Option.ofResult)
                      From =
                        field "From" root |> Option.bind (_.GetRawText() >> Json.deserialize<Origin> >> Option.ofResult) }
            }
        | _ -> Error [ "there is no \"Hero\" in it: { \"Hero\": { ... } }" ]
    | _ -> Error [ "a character is one { ... }, and this is something else" ]

/// The character that a file's text tells of, or why not, for the player.
let read (text: string) : Result<LibraryCharacter, string> =
    if text.Trim() = "" then
        Error "the file is empty"
    else
        try
            use document = JsonDocument.Parse(text, lenient)
            character text document.RootElement |> Result.mapError (String.concat "; ")
        with
        | :? JsonException as error ->
            let line = error.LineNumber |> Option.ofNullable |> Option.map ((+) 1L) |> Option.defaultValue 1L

            Error
                $"line {line} cannot be read: look there and just before for a comma, a bracket or a quotation mark that is missing, or is one too many"
        | :? InvalidOperationException ->
            // Half of a pair, as in "\ud83d": it stands for no letter.
            Error "a \\u in it stands for no letter: write the letter itself"

/// A character's file with what their new portrait was drawn from, and every other word of it as it stands: a hand's own
/// fields and comments are kept. None when that cannot be done surely.
let withPortrait (text: string) (drawn: Likeness) : string option =
    let record = Json.serialize drawn

    option {
        let! before = read text |> Option.ofResult
        use document = JsonDocument.Parse(text, lenient)
        let fields = document.RootElement.EnumerateObject() |> Seq.toList

        // The app's own record, else the last field, which it is put behind.
        let old = fields |> List.tryFindBack (fun one -> one.Name = "Portrait")
        let! last = old |> Option.orElse (List.tryLast fields)
        let words = last.Value.GetRawText()
        let start = text.LastIndexOf(words, StringComparison.Ordinal)
        let behind = start + words.Length

        let written =
            if old.IsSome then
                text.Substring(0, start) + record + text.Substring behind
            else
                text.Insert(behind, $",\n  \"Portrait\": {record}")

        // The words may stand in a comment too: then it is not this one's.
        if read written = Ok { before with Portrait = Some drawn } then return written else return! None
    }
