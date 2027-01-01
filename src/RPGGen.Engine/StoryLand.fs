namespace RPGGen.Engine

open RPGGen.Core

/// A land that an act can happen in, as a value (#516): one of ours (`NextLand.ours`) or one of a region file of the player's own.
type StoryLand =
    {
        /// What the map calls it.
        Name: string
        /// The known world that it is of. None: ours.
        World: string option
        /// The year that its file is true for.
        Year: int option
        /// Its first place and those near by. The heroes in it are only for a story that begins there.
        Spec: Setup.OpeningSpec
        /// The lands beside it by their names, each with the days on foot.
        Beside: (string * int) list
        /// Who can be met there in a year.
        PeopleIn: int -> Resident list
        /// Those, with the people of the character library who are of this land in a year, and their cards (#640): given the
        /// names that are taken.
        Joined: int option -> string list -> Resident list -> Resident list * GivenPerson list
    }
