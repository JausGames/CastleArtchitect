namespace CastleArchitect.Building
{
    /// <summary>
    /// Why a placement, repaint or dig is refused (story 016, story 029). Every refusal path in
    /// <see cref="VertexCastleState.CanPlace"/> and <see cref="VertexCastleState.CanDig"/> returns one of these; the player-facing line for each is in
    /// <c>Assets/Data/Building/PlacementReasons.json</c>, and the editor validation fails on a value with no line there. Add new reasons (battered bases, terrain) at the end.
    /// </summary>
    public enum PlacementRefusal
    {
        /// <summary>Not refused: the placement is allowed.</summary>
        None,
        /// <summary>The cell is not on the board, or below the ground.</summary>
        OutsideGrid,
        /// <summary>The cell is at or above the level cap.</summary>
        AboveHeightLimit,
        /// <summary>No block type is selected.</summary>
        NoBlockType,
        /// <summary>An air block with nothing under it and no block beside it on its own level.</summary>
        NothingToHoldIt,
        /// <summary>The keep above the ground with no block or gate directly under it (or only the keep itself).</summary>
        KeepNeedsSolidGround,
        /// <summary>The keep is moved onto the cell it already stands in.</summary>
        KeepAlreadyHere,
        /// <summary>A block would replace the keep.</summary>
        KeepCannotBeRemoved,
        /// <summary>The keep would replace a support column.</summary>
        CellIsColumn,
        /// <summary>The same block in the same colour is already in the cell.</summary>
        AlreadyBuilt,
        /// <summary>A repaint where no block stands.</summary>
        NothingToRepaint,
        /// <summary>A repaint of the keep.</summary>
        KeepCannotBeRepainted,
        /// <summary>A repaint to the colour the block already has.</summary>
        AlreadyThisColour,
        /// <summary>The quad is a rock outcrop (story 028): nothing can be built on it.</summary>
        Rock,
        /// <summary>The point holds water (story 029): nothing can be built on or above it.</summary>
        Water,
        /// <summary>Digging where there is water already.</summary>
        AlreadyWater,
        /// <summary>Digging on the map border.</summary>
        MapBorder,
        /// <summary>Digging in rock.</summary>
        RockCannotBeDug,
        /// <summary>Digging where the cells around the point are at different terrain levels.</summary>
        UnevenGround,
        /// <summary>Digging under the keep.</summary>
        KeepInTheWay,
        /// <summary>Digging under a block, at any level.</summary>
        BlockInTheWay,
        /// <summary>Digging where a support column stands, at any level.</summary>
        ColumnInTheWay,
        /// <summary>Siege (story 080): the edit costs more credits than the player has (<see cref="CreditLedger"/>).</summary>
        NotEnoughCredits,
        /// <summary>
        /// Story 081: not a placement refusal but Test's. A ring of blocks with no gate shuts the keep in (<see cref="GateRule"/>);
        /// <c>SiegeDirector.StartWave</c> refuses and the HUD shows this line. Placement itself is never refused for it.
        /// </summary>
        ClosedWallNeedsGate
    }
}
