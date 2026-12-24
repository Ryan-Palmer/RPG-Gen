// #327: which settings and needs of the tables (#364) each test world has. Labelled by hand before any run, from the world's own
// words. In the app this would be one closed question to the model; these labels stand in for its answer.
module Settings

open RPGGen.Core.Tables.Rows

let worlds: (string * Setting list * Need list) list =
    [ // seen: run 1's worlds
      "compass", [ Setting.Coast; Setting.Wild ], [ Need.Magic ]
      "bell", [ Setting.City; Setting.Water ], [ Need.Magic; Need.Gods ]
      "greyhollow", [ Setting.Under; Setting.Mountain ], [ Need.Magic ]
      "dunes", [ Setting.Wild ], [ Need.Magic ]
      "canopy", [ Setting.Wild ], [ Need.Magic ]
      "glacier", [ Setting.City; Setting.Mountain ], [ Need.Magic ]
      // unseen: worlds2.json
      "dyers", [ Setting.City ], [ Need.Magic ]
      "orchards", [ Setting.Farm ], [ Need.Magic ]
      "atolls", [ Setting.Coast ], [ Need.Magic ]
      "steppe", [ Setting.Wild ], [ Need.Magic ]
      "underland", [ Setting.Under; Setting.Water ], [ Need.Magic ]
      "springs", [ Setting.Mountain; Setting.Water ], [ Need.Magic; Need.Gods ] ]
