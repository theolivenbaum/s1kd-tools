# House stylesheet example

`house.xsl` (on disk) imports `edit.xsl` (not on disk: resolved from the embedded resources) and `house-rules.xsl` (resolved beside it), overrides `note` and adds `houseHazard` and `houseRemark`. `projection.xml` / `model.json` = projection of `input.xml` with `new EditProfile(EditStylesheet.FromFile("house.xsl"))`; `default-projection.xml` = the same input with the default profile, for contrast.
