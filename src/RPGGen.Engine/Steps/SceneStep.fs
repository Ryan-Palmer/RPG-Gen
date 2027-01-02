/// The painter's brief (#662): just before a page is painted the model reads it and says where each person in the picture
/// stands, what they do and what they hold. Any failure leaves the storyteller's own line (`Shot`) to the painter.
module RPGGen.Engine.SceneStep

open System
open System.Net.Http
open System.Text.RegularExpressions
open System.Threading
open RPGGen.Core

type Figure =
    {
        Name: string
        Stands: string
        Does: string
        /// What their eyes are on: the portraits face the viewer, and so did the people in the pictures.
        LooksAt: string
    }

type Scene =
    { Figures: Figure list; Around: string }

/// The picture waits for its brief no longer than this.
let private longest = TimeSpan.FromSeconds 15.0

let private sentence (text: string) = text.Trim().TrimEnd('.') + "."

let private first (change: char -> char) (text: string) = if text = "" then "" else string (change text[0]) + text[1..]

/// Left, middle, right. Whoever stands behind, above or in front is between the others.
let private fromLeft (figure: Figure) =
    match figure.Stands.ToLowerInvariant() with
    | stands when stands.Contains "left" -> 0
    | stands when stands.Contains "right" -> 2
    | _ -> 1

/// The scene as the painter reads it, and its people from left to right. None when it is not of these people, each once, in
/// whatever order.
let words (people: string list) (scene: Scene) =
    let blank (figure: Figure) = String.IsNullOrWhiteSpace figure.Stands || String.IsNullOrWhiteSpace figure.Does

    let eyes (figure: Figure) =
        if String.IsNullOrWhiteSpace figure.LooksAt then
            ""
        else
            $", head turned and eyes on {figure.LooksAt.Trim().TrimEnd('.')}"

    if
        (scene.Figures |> List.map _.Name.Trim() |> List.sort) <> List.sort people
        || scene.Figures |> List.exists blank
    then
        None
    else
        let ordered = scene.Figures |> List.sortBy fromLeft

        let figures =
            ordered
            |> List.map (fun figure ->
                let place = figure.Stands.Trim().TrimEnd('.') |> first Char.ToUpperInvariant
                let act = figure.Does.Trim().TrimEnd('.') |> first Char.ToLowerInvariant
                $"{place}, {figure.Name.Trim()} {act}{eyes figure}.")

        let count =
            match people with
            | [ _ ] -> "A scene with one figure."
            | _ -> $"A scene with {people.Length} separate figures."

        let around = if String.IsNullOrWhiteSpace scene.Around then [] else [ sentence scene.Around ]
        Some(String.concat " " ([ count ] @ figures @ around), ordered |> List.map _.Name.Trim())

/// Does the page speak of this weapon, by its name's last word or the end of it ("staff" of a quarterstaff)?
let private isToldOf (page: string) (weapon: string) =
    let last = weapon.ToLowerInvariant().Split ' ' |> Array.last

    Regex.Matches(page.ToLowerInvariant(), "[a-z]{3,}")
    |> Seq.exists (fun word -> last.EndsWith word.Value || word.Value = last + "s")

/// A hero's name for the request, with the weapons of theirs that the page speaks of: whose staff it is that glows. Of others
/// the painter would draw every blade they own.
let person (world: World) (page: string) (character: Character) =
    let weapons =
        World.itemsHeldBy character.Id world
        |> List.filter (fun item -> item.Kind.IsWeapon && not (item.Tags.Contains "destroyed"))
        |> List.map _.Name
        |> List.filter (isToldOf page)

    if List.contains character.Id world.Party && not weapons.IsEmpty then
        $"""{character.Name} (owns: {String.concat ", " weapons})"""
    else
        character.Name

/// The brief asked of the model at `settings`.
let describer (http: HttpClient) (settings: Llm.Settings) : Illustrate.Describe =
    let agent =
        { Llm.agent (Llm.chatClient http settings) "scene" ScenePrompts.describer 0.3f with
            MaxTokens = 800
            AsksAgain = false }

    fun page world shot cast ct ->
        task {
            match cast |> List.map _.Name.Trim() with
            | [] -> return None
            | people ->
                use limit = CancellationTokenSource.CreateLinkedTokenSource ct
                limit.CancelAfter longest

                try
                    use _span = Telemetry.span "scene"
                    let schema = Schema.forType<Scene> Schema.Ids.Empty |> Schema.exactTopList "Figures" people.Length

                    let request =
                        ScenePrompts.request
                            page.Input
                            page.Narration
                            (CastsSeen.note (CastsSeen.onPage page.Actions page.Rolls))
                            shot.Shot
                            (cast |> List.map (person world $"{page.Input} {page.Narration}"))

                    let! scene = (Llm.jsonAnswer<Scene> agent "scene" schema request limit.Token).WaitAsync limit.Token

                    return
                        scene
                        |> Result.toOption
                        |> Option.bind (words people)
                        |> Option.map (fun (words, names) ->
                            words,
                            names |> List.map (fun name -> cast |> List.find (fun one -> one.Name.Trim() = name)))
                with _ when not ct.IsCancellationRequested ->
                    return None
        }
