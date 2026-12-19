namespace TilesetMonk.App.Tests;

public sealed class ScreenLayoutTests
{
    private static readonly ScreenLayout _layout = new(150, 48, TileCount: 16, ColorCount: 32);

    [Fact]
    public void TileAt_EveryTileCell_FindsThatTile()
    {
        for (var tile = 0; tile < 16; tile++)
        {
            var (column, row) = _layout.TileCell(tile)!.Value;

            Assert.Equal(tile, _layout.TileAt(column, row));
        }
    }

    [Fact]
    public void TileAt_RowBetweenTileRows_IsNothing()
    {
        var (column, row) = _layout.TileCell(0)!.Value;

        Assert.Null(_layout.TileAt(column, row + 1));
    }

    [Fact]
    public void SwatchAt_BothCellsOfEverySwatch_FindThatColor()
    {
        for (var color = 0; color < 32; color++)
        {
            var (column, row) = _layout.SwatchCell(color);

            Assert.Equal(color, _layout.SwatchAt(column, row));
            Assert.Equal(color, _layout.SwatchAt(column + 1, row));
        }
    }

    [Fact]
    public void SwatchAt_PastLastColor_IsNothing()
    {
        var (column, row) = _layout.SwatchCell(31);

        Assert.Null(_layout.SwatchAt(column + 2, row));
    }

    [Fact]
    public void View_DefaultSize_EndsBeforePanel()
    {
        Assert.True(_layout.View.Right < _layout.Panel.X);
        Assert.Equal(_layout.Columns, _layout.Panel.Right);
    }

    [Fact]
    public void Editor_PixelAt_MapsBlocksToPixels()
    {
        var grid = _layout.Editor(3, 5);

        Assert.Equal(2 * grid.BlockHeight, grid.BlockWidth);
        Assert.Equal((0, 0), grid.PixelAt(grid.Left, grid.Top));
        Assert.Equal((2, 4), grid.PixelAt(grid.Right - 1, grid.Bottom - 1));
        Assert.Null(grid.PixelAt(grid.Right, grid.Top));
    }

    [Fact]
    public void AdjustKindAt_Labels_FindTheirKind()
    {
        foreach (var kind in Enum.GetValues<AdjustKind>())
        {
            var (column, width) = _layout.AdjustKindCell(kind);
            var row = _layout.AdjustKindRowOf(kind);

            Assert.Equal(kind, _layout.AdjustKindAt(column, row));
            Assert.Equal(kind, _layout.AdjustKindAt(column + width - 1, row));
        }

        Assert.Equal(_layout.AdjustKindRow + 1, _layout.AdjustKindRowOf(AdjustKind.Contrast));
        Assert.Equal(_layout.AdjustKindRow + 2, _layout.AdjustButtonRow);
        Assert.Null(_layout.AdjustKindAt(_layout.PanelLeft + 6, _layout.AdjustKindRow + 1));
    }

    [Fact]
    public void AdjustButtonAt_Buttons_GiveDirection()
    {
        Assert.Equal(-1, _layout.AdjustButtonAt(_layout.AdjustMinusColumn + 2, _layout.AdjustButtonRow));
        Assert.Equal(1, _layout.AdjustButtonAt(_layout.AdjustPlusColumn + 2, _layout.AdjustButtonRow));
        Assert.Null(_layout.AdjustButtonAt(_layout.AdjustMinusColumn + 7, _layout.AdjustButtonRow));
        Assert.Null(_layout.AdjustButtonAt(_layout.AdjustMinusColumn, _layout.AdjustKindRow));
    }

    [Fact]
    public void AdjustRows_SitBetweenOutlineAndHints()
    {
        Assert.True(_layout.AdjustHeadingRow > _layout.BrushRow + 1);
        Assert.True(_layout.AdjustResetRow > _layout.AdjustButtonRow);
        Assert.True(_layout.HintsTop > _layout.AdjustResetRow);
        Assert.True(_layout.IsAdjustReset(_layout.PanelLeft + 3, _layout.AdjustResetRow));
        Assert.False(_layout.IsAdjustReset(_layout.PanelLeft + 3, _layout.AdjustButtonRow));
        Assert.True(_layout.AdjustPlusColumn + 5 <= _layout.Panel.Right);
    }

    [Fact]
    public void OutlineControls_ToggleAndWidthButtons_AreFound()
    {
        Assert.True(_layout.IsOutlineToggle(_layout.PanelLeft + 2, _layout.OutlineControlRow));
        Assert.Equal(-1, _layout.OutlineButtonAt(_layout.OutlineMinusColumn + 1, _layout.OutlineControlRow));
        Assert.Equal(1, _layout.OutlineButtonAt(_layout.OutlinePlusColumn + 1, _layout.OutlineControlRow));
        Assert.Null(_layout.OutlineButtonAt(_layout.OutlineMinusColumn + 4, _layout.OutlineControlRow));
        Assert.False(_layout.IsOutlineToggle(_layout.PanelLeft + 2, _layout.OutlineHeadingRow));
    }

    [Fact]
    public void OutlineSection_SitsBetweenAdjustAndHints()
    {
        Assert.True(_layout.OutlineHeadingRow > _layout.AdjustResetRow);
        Assert.True(_layout.HintsTop > _layout.OutlineControlRow);
        Assert.True(_layout.OutlinePlusColumn + 3 <= _layout.Panel.Right);
    }

    [Fact]
    public void RandomToggle_SitsUnderTilesAndAbovePalette()
    {
        Assert.True(_layout.RandomRow > _layout.TileInfoRow);
        Assert.True(_layout.PaletteHeaderRow > _layout.RandomRow);
        Assert.True(_layout.IsRandomToggle(_layout.PanelLeft + 4, _layout.RandomRow));
        Assert.False(_layout.IsRandomToggle(_layout.PanelLeft + 9, _layout.RandomRow));
        Assert.Null(_layout.TileAt(_layout.PanelLeft + 4, _layout.RandomRow));
    }

    [Fact]
    public void GridControls_ButtonsAndResample_AreFound()
    {
        Assert.Equal(-1, _layout.GridButtonAt(_layout.PanelLeft + 1, _layout.GridControlRow));
        Assert.Equal(1, _layout.GridButtonAt(_layout.GridPlusColumn + 1, _layout.GridControlRow));
        Assert.Null(_layout.GridButtonAt(_layout.PanelLeft + 5, _layout.GridControlRow));
        Assert.True(_layout.IsGridResample(_layout.GridResampleColumn + 5, _layout.GridControlRow));
        Assert.False(_layout.IsGridResample(_layout.GridResampleColumn + 5, _layout.GridHeadingRow));
        Assert.True(_layout.GridResampleColumn + 10 <= _layout.Panel.Right);
        Assert.True(_layout.HintsTop > _layout.GridControlRow);
    }

    [Fact]
    public void SwapColors_ButtonSitsAtEndOfPaletteHeading()
    {
        Assert.True(_layout.IsSwapColors(_layout.SwapColorsColumn + 1, _layout.PaletteHeaderRow));
        Assert.False(_layout.IsSwapColors(_layout.SwapColorsColumn - 1, _layout.PaletteHeaderRow));
        Assert.False(_layout.IsSwapColors(_layout.SwapColorsColumn + 1, _layout.SwatchesTop));
        Assert.True(_layout.SwapColorsColumn >= _layout.PanelLeft + "Palette (240, sampled)".Length);
        Assert.True(_layout.SwapColorsColumn + 3 < _layout.Panel.Right);
    }

    [Fact]
    public void OutlineColor_ButtonSitsOneCellAfterPlusAndInsidePanel()
    {
        Assert.Equal(_layout.OutlinePlusColumn + 4, _layout.OutlineColorColumn);
        Assert.True(_layout.IsOutlineColor(_layout.OutlineColorColumn + 2, _layout.OutlineControlRow));
        Assert.False(_layout.IsOutlineColor(_layout.OutlinePlusColumn + 3, _layout.OutlineControlRow));
        Assert.False(_layout.IsOutlineColor(_layout.OutlineColorColumn, _layout.OutlineHeadingRow));
        Assert.True(_layout.OutlineColorColumn + 3 <= _layout.Panel.Right);
    }

    [Fact]
    public void CanvasSection_SitsBetweenGridAndHints()
    {
        Assert.Equal(_layout.GridControlRow + 2, _layout.CanvasHeadingRow);
        Assert.True(_layout.IsCanvasColor(_layout.PanelLeft + 2, _layout.CanvasControlRow));
        Assert.False(_layout.IsCanvasColor(_layout.PanelLeft + 3, _layout.CanvasControlRow));
        Assert.Equal(_layout.CanvasControlRow + 2, _layout.HintsTop);
    }

    [Fact]
    public void TilesetRow_SitsBetweenTileInfoAndRandom()
    {
        Assert.Equal(_layout.TileInfoRow + 1, _layout.TilesetRow);
        Assert.Equal(_layout.TilesetRow + 1, _layout.RandomRow);
        Assert.Equal(-1, _layout.TilesetButtonAt(_layout.TilesetPreviousColumn + 1, _layout.TilesetRow));
        Assert.Equal(1, _layout.TilesetButtonAt(_layout.TilesetNextColumn + 2, _layout.TilesetRow));
        Assert.Equal(0, _layout.TilesetButtonAt(_layout.TilesetAddColumn, _layout.TilesetRow));
        Assert.Null(_layout.TilesetButtonAt(_layout.TilesetPreviousColumn + 5, _layout.TilesetRow));
        Assert.Null(_layout.TilesetButtonAt(_layout.TilesetNextColumn, _layout.RandomRow));
    }

    [Fact]
    public void PaletteSetRow_UnderSwatches_HasPaletteButtons()
    {
        Assert.Equal(_layout.SwatchesTop + 3, _layout.PaletteSetRow);
        Assert.Equal(_layout.PaletteSetRow + 2, _layout.BrushRow);
        Assert.Equal(-1, _layout.PaletteButtonAt(_layout.TilesetPreviousColumn, _layout.PaletteSetRow));
        Assert.Equal(1, _layout.PaletteButtonAt(_layout.TilesetNextColumn + 1, _layout.PaletteSetRow));
        Assert.Equal(0, _layout.PaletteButtonAt(_layout.TilesetAddColumn + 2, _layout.PaletteSetRow));
        Assert.Null(_layout.PaletteButtonAt(_layout.TilesetAddColumn, _layout.BrushRow));
    }

    [Fact]
    public void HelpButtonAt_FirstAndLastHelpRow_GivesUpAndDown()
    {
        var view = _layout.View;
        var column = _layout.HelpButtonColumn;

        Assert.Equal(view.Right - 4, column);
        Assert.Equal(-1, _layout.HelpButtonAt(column, view.Y + 1));
        Assert.Equal(1, _layout.HelpButtonAt(column + 2, view.Y + _layout.HelpRows));
        Assert.Equal(view.Bottom - 1, view.Y + _layout.HelpRows);
        Assert.Null(_layout.HelpButtonAt(column + 3, view.Y + 1));
        Assert.Null(_layout.HelpButtonAt(column, view.Y + 2));
    }

    [Fact]
    public void HelpCloseColumn_LeavesRoomToTheScrollButtons()
    {
        Assert.Equal(_layout.HelpButtonColumn - 3, _layout.HelpCloseColumn + " Close ".Length);
        Assert.Null(_layout.HelpButtonAt(_layout.HelpCloseColumn, _layout.View.Y));
    }

    [Fact]
    public void TabAt_TabRow_GivesPreAndTiles()
    {
        Assert.Equal(_layout.Panel.Y, _layout.TabRow);
        Assert.Equal(PanelTab.Pre, _layout.TabAt(_layout.PreTabColumn + 4, _layout.TabRow));
        Assert.Equal(PanelTab.Tiles, _layout.TabAt(_layout.TilesTabColumn, _layout.TabRow));
        Assert.Null(_layout.TabAt(_layout.PreTabColumn + 5, _layout.TabRow));
        Assert.Null(_layout.TabAt(_layout.TilesTabColumn, _layout.TabRow + 1));
        Assert.Equal(_layout.TabRow + 3, _layout.TilesTop);
    }

    [Fact]
    public void PreButtonAt_SettingRows_GivesSettingAndDirection()
    {
        Assert.Equal((PreSetting.Dark, -1), _layout.PreButtonAt(_layout.PreMinusColumn, _layout.PreRow(PreSetting.Dark)));
        Assert.Equal((PreSetting.Sharpen, 1), _layout.PreButtonAt(_layout.PrePlusColumn + 2, _layout.PreRow(PreSetting.Sharpen)));
        Assert.Null(_layout.PreButtonAt(_layout.PreMinusColumn + 3, _layout.PreRow(PreSetting.Mid)));
        Assert.Null(_layout.PreButtonAt(_layout.PreMinusColumn, _layout.PreHeadingRow));
        Assert.Null(_layout.PreButtonAt(_layout.PreMinusColumn, _layout.PreRow(PreSetting.Sharpen) + 1));
    }

    [Fact]
    public void PreActionRow_UnderSettings_HasResetAndProcess()
    {
        Assert.Equal(_layout.PreModeRow + 2, _layout.PreActionRow);
        Assert.True(_layout.IsPreReset(_layout.PanelLeft + 6, _layout.PreActionRow));
        Assert.True(_layout.IsPreProcess(_layout.PreProcessColumn + 8, _layout.PreActionRow));
        Assert.False(_layout.IsPreReset(_layout.PanelLeft + 7, _layout.PreActionRow));
        Assert.False(_layout.IsPreProcess(_layout.PreProcessColumn, _layout.PreActionRow + 1));
    }

    [Fact]
    public void GenerateButtonAt_CountAndVarietyRows_GivesDirection()
    {
        Assert.Equal(_layout.PreActionRow + 2, _layout.GenerateHeadingRow);
        Assert.Equal(-1, _layout.GenerateButtonAt(_layout.PreMinusColumn, _layout.GenerateCountRow));
        Assert.Equal(1, _layout.GenerateButtonAt(_layout.PrePlusColumn + 2, _layout.GenerateVarietyRow));
        Assert.Null(_layout.GenerateButtonAt(_layout.PrePlusColumn, _layout.GenerateHeadingRow));
        Assert.True(_layout.IsGenerate(_layout.PanelLeft + 9, _layout.GenerateButtonRow));
        Assert.False(_layout.IsGenerate(_layout.PanelLeft + 10, _layout.GenerateButtonRow));
        Assert.Equal(_layout.GenerateButtonRow + 2, _layout.ShiftHeadingRow);
    }

    [Fact]
    public void IsRender_RandomRowRight_IsTheRenderButton()
    {
        Assert.True(_layout.IsRender(_layout.TilesetAddColumn, _layout.RandomRow));
        Assert.True(_layout.IsRender(_layout.TilesetAddColumn + 7, _layout.RandomRow));
        Assert.False(_layout.IsRender(_layout.TilesetAddColumn + 8, _layout.RandomRow));
        Assert.False(_layout.IsRender(_layout.TilesetAddColumn, _layout.TilesetRow));
        Assert.False(_layout.IsRandomToggle(_layout.RenderColumn, _layout.RandomRow));
    }

    [Fact]
    public void PreModeRow_UnderSettings_HasInvertAndMode()
    {
        Assert.Equal(_layout.PreRow(PreSetting.Bright) + 1, _layout.PreRow(PreSetting.Contrast));
        Assert.Equal(_layout.PreRow(PreSetting.Sharpen) + 1, _layout.PreModeRow);
        Assert.Equal(_layout.PreModeRow + 2, _layout.PreActionRow);
        Assert.True(_layout.IsPreInvert(_layout.PanelLeft + 7, _layout.PreModeRow));
        Assert.True(_layout.IsPreMode(_layout.PreModeColumn + 6, _layout.PreModeRow));
        Assert.False(_layout.IsPreInvert(_layout.PanelLeft + 8, _layout.PreModeRow));
        Assert.False(_layout.IsPreMode(_layout.PreModeColumn, _layout.PreActionRow));
    }

    [Fact]
    public void ShiftAt_ShiftRows_GivesIndexAndPart()
    {
        Assert.Equal(_layout.GenerateButtonRow + 2, _layout.ShiftHeadingRow);
        Assert.Equal((0, ShiftPart.Select), _layout.ShiftAt(_layout.PanelLeft, _layout.ShiftRow(0)));
        Assert.Equal((2, ShiftPart.Edit), _layout.ShiftAt(_layout.PanelLeft + 4, _layout.ShiftRow(2)));
        Assert.Equal((7, ShiftPart.Remove), _layout.ShiftAt(_layout.ShiftRemoveColumn + 2, _layout.ShiftRow(7)));
        Assert.Null(_layout.ShiftAt(_layout.PanelLeft, _layout.ShiftRow(8)));
        Assert.Null(_layout.ShiftAt(_layout.ShiftRemoveColumn + 3, _layout.ShiftRow(0)));
        Assert.Equal(1, _layout.ShiftRangeButtonAt(_layout.PrePlusColumn, _layout.ShiftRangeRow));
        Assert.Equal(_layout.ShiftRow(Preprocessing.MaxShifts) + 1, _layout.PreHintsTop);
    }

    [Fact]
    public void IsBrushMode_ModeWordOnBrushRow_IsTrue()
    {
        Assert.True(_layout.IsBrushMode(_layout.PanelLeft + 10, _layout.BrushRow));
        Assert.True(_layout.IsBrushMode(_layout.PanelLeft + 15, _layout.BrushRow));
        Assert.False(_layout.IsBrushMode(_layout.PanelLeft + 16, _layout.BrushRow));
        Assert.False(_layout.IsBrushMode(_layout.PanelLeft + 10, _layout.BrushRow + 1));
    }

    [Fact]
    public void ActionButtonAt_ButtonRow_FindsEachButtonAboveTheMessage()
    {
        Assert.Equal(_layout.MessageRow - 1, _layout.ButtonRow);
        Assert.Equal(_layout.ButtonRow, _layout.View.Bottom);
        foreach (var (button, column, label) in _layout.ActionButtons())
        {
            Assert.Equal(button, _layout.ActionButtonAt(column, _layout.ButtonRow));
            Assert.Equal(button, _layout.ActionButtonAt(column + label.Length - 1, _layout.ButtonRow));
            Assert.Null(_layout.ActionButtonAt(column, _layout.MessageRow));
        }

        Assert.Null(_layout.ActionButtonAt(0, _layout.ButtonRow));
    }

    [Fact]
    public void ZoomButtonAt_RightOfButtonRow_FindsMinusPlusAndFit()
    {
        var row = _layout.ButtonRow;

        Assert.Equal(-1, _layout.ZoomButtonAt(_layout.ZoomMinusColumn + 2, row));
        Assert.Equal(1, _layout.ZoomButtonAt(_layout.ZoomPlusColumn, row));
        Assert.Equal(0, _layout.ZoomButtonAt(_layout.ZoomFitColumn + 4, row));
        Assert.Null(_layout.ZoomButtonAt(_layout.ZoomValueColumn, row));
        Assert.Null(_layout.ZoomButtonAt(_layout.ZoomFitColumn, row - 1));
        Assert.True(_layout.ZoomFitColumn + 5 <= _layout.View.Right);
        Assert.Null(_layout.ActionButtonAt(_layout.ZoomMinusColumn, row));
    }

    [Fact]
    public void ActionButtons_SmallWindow_LeavesOutThoseThatWouldMeetTheZoomButtons()
    {
        var small = new ScreenLayout(70, 30, TileCount: 16, ColorCount: 32);

        var buttons = small.ActionButtons().ToList();

        Assert.True(buttons.Count < 7);
        Assert.All(buttons, button => Assert.True(button.Column + button.Label.Length < small.ZoomMinusColumn));
        Assert.Null(small.ActionButtonAt(small.ZoomMinusColumn - 1, small.ButtonRow));
        Assert.Equal(7, _layout.ActionButtons().Count());
    }

    [Fact]
    public void IsTileCount_ButtonRightOfTheTileInfo_IsHit()
    {
        Assert.True(_layout.IsTileCount(_layout.TileCountColumn, _layout.TileInfoRow));
        Assert.True(_layout.IsTileCount(_layout.TileCountColumn + 8, _layout.TileInfoRow));
        Assert.False(_layout.IsTileCount(_layout.TileCountColumn - 1, _layout.TileInfoRow));
        Assert.False(_layout.IsTileCount(_layout.TileCountColumn, _layout.TilesetRow));
    }

    [Fact]
    public void IsManage_ButtonAtTheEndOfTheTilesetRow_IsHitAndFitsThePanel()
    {
        Assert.True(_layout.IsManage(_layout.ManageColumn, _layout.TilesetRow));
        Assert.True(_layout.IsManage(_layout.ManageColumn + 7, _layout.TilesetRow));
        Assert.False(_layout.IsManage(_layout.ManageColumn - 1, _layout.TilesetRow));
        Assert.Null(_layout.TilesetButtonAt(_layout.ManageColumn, _layout.TilesetRow));
        Assert.Equal(_layout.Columns - 2, _layout.ManageColumn + 8);
    }

    [Fact]
    public void TileRows_MoreThan24Tiles_StayAtThree() =>
        Assert.Equal(ScreenLayout.TileRowsShown, (_layout with { TileCount = 64 }).TileRows);

    [Fact]
    public void TileInfoRow_MoreThan24Tiles_IsWhereItIsFor24() =>
        Assert.Equal((_layout with { TileCount = 24 }).TileInfoRow, (_layout with { TileCount = 200 }).TileInfoRow);

    [Fact]
    public void HintsTop_MoreThan24Tiles_IsWhereItIsFor24() =>
        Assert.Equal((_layout with { TileCount = 24 }).HintsTop, (_layout with { TileCount = 200 }).HintsTop);

    [Fact]
    public void MaxTileTop_TilesThatFit_IsZero() =>
        Assert.Equal(0, (_layout with { TileCount = 24 }).MaxTileTop);

    [Fact]
    public void MaxTileTop_FiveRowsOfTiles_ScrollsTwoRows() =>
        Assert.Equal(2, (_layout with { TileCount = 40 }).MaxTileTop);

    [Fact]
    public void TileAt_TilesScrolled_CountsTheRowsScrolled()
    {
        var scrolled = _layout with { TileCount = 40, TileTop = 2 };

        var (column, row) = scrolled.TileCell(17)!.Value;

        Assert.Equal(17, scrolled.TileAt(column, row));
        Assert.Equal(scrolled.TilesTop, row);
    }

    [Fact]
    public void TileCell_RowScrolledAway_IsNull() =>
        Assert.Null((_layout with { TileCount = 40, TileTop = 1 }).TileCell(3));

    [Fact]
    public void TileAt_BelowTheRowsShown_IsNull()
    {
        var layout = _layout with { TileCount = 40 };

        Assert.Null(layout.TileAt(layout.PanelLeft + 1, layout.TilesTop + (ScreenLayout.TileRowsShown * 2)));
    }

    [Fact]
    public void TileScrollAt_Marks_ScrollUpAndDown()
    {
        var layout = _layout with { TileCount = 40 };

        Assert.Equal(-1, layout.TileScrollAt(layout.TileScrollColumn, layout.TilesTop));
        Assert.Equal(1, layout.TileScrollAt(layout.TileScrollColumn + 1, layout.TilesTop + 4));
        Assert.Null(layout.TileScrollAt(layout.TileScrollColumn, layout.TilesTop + 2));
    }

    [Fact]
    public void TileScrollAt_TilesThatFit_HasNoMarks() =>
        Assert.Null(_layout.TileScrollAt(_layout.TileScrollColumn, _layout.TilesTop));

    [Theory]
    [InlineData(0, 30, 1)]
    [InlineData(2, 10, 1)]
    [InlineData(1, 20, 1)]
    [InlineData(0, 39, 2)]
    public void TileTopShowing_Tile_ScrollsAsLittleAsItCan(int top, int tile, int expected) =>
        Assert.Equal(expected, (_layout with { TileCount = 40, TileTop = top }).TileTopShowing(tile));

    [Fact]
    public void InTiles_TileRowsAndTheMarks_AreTheTileArea()
    {
        var layout = _layout with { TileCount = 40 };

        Assert.True(layout.InTiles(layout.PanelLeft, layout.TilesTop + 1));
        Assert.True(layout.InTiles(layout.TileScrollColumn + 1, layout.TilesTop));
        Assert.False(layout.InTiles(layout.PanelLeft, layout.TileInfoRow));
    }

    [Fact]
    public void IsEditorDone_RightOfTheTitle_IsHitAboveThePixelGrid()
    {
        var row = _layout.View.Y;

        Assert.True(_layout.IsEditorDone(_layout.EditorDoneColumn, row));
        Assert.True(_layout.IsEditorDone(_layout.EditorDoneColumn + 5, row));
        Assert.False(_layout.IsEditorDone(_layout.EditorDoneColumn + 6, row));
        Assert.False(_layout.IsEditorDone(_layout.EditorDoneColumn, row + 1));
        Assert.True(_layout.EditorDoneColumn + 6 <= _layout.View.Right);
        Assert.True(_layout.Editor(3, 5).Top > row);
    }

    [Fact]
    public void IsFillBlanks_UnderTheOutlineControls_IsHit()
    {
        Assert.Equal(_layout.OutlineControlRow + 1, _layout.FillBlanksRow);
        Assert.True(_layout.IsFillBlanks(_layout.PanelLeft, _layout.FillBlanksRow));
        Assert.True(_layout.IsFillBlanks(_layout.PanelLeft + 12, _layout.FillBlanksRow));
        Assert.False(_layout.IsFillBlanks(_layout.PanelLeft + 13, _layout.FillBlanksRow));
        Assert.True(_layout.GridHeadingRow > _layout.FillBlanksRow + 1);
    }

    [Fact]
    public void IsAutoFill_RightOfFillBlanks_IsHit()
    {
        Assert.True(_layout.IsAutoFill(_layout.PanelLeft + 14, _layout.FillBlanksRow));
        Assert.True(_layout.IsAutoFill(_layout.AutoFillColumn + 7, _layout.FillBlanksRow));
        Assert.False(_layout.IsAutoFill(_layout.PanelLeft + 13, _layout.FillBlanksRow));
        Assert.True(_layout.AutoFillColumn + 8 < _layout.Panel.Right);
    }

    [Fact]
    public void ShadeOffsetButtonAt_UnderFillBlanks_FindsMinusAndPlus()
    {
        Assert.Equal(_layout.FillBlanksRow + 1, _layout.ShadeOffsetRow);
        Assert.Equal(-1, _layout.ShadeOffsetButtonAt(_layout.OutlineMinusColumn, _layout.ShadeOffsetRow));
        Assert.Equal(1, _layout.ShadeOffsetButtonAt(_layout.OutlinePlusColumn + 2, _layout.ShadeOffsetRow));
        Assert.Null(_layout.ShadeOffsetButtonAt(_layout.OutlineMinusColumn + 3, _layout.ShadeOffsetRow));
        Assert.Null(_layout.ShadeOffsetButtonAt(_layout.OutlineMinusColumn, _layout.FillBlanksRow));
    }

    [Fact]
    public void PixelTab_Parts_AreFoundAndDoNotOverlap()
    {
        var layout = _layout with { Tab = PanelTab.Pixel };

        Assert.Equal(PanelTab.Pixel, layout.TabAt(layout.PixelTabColumn + 6, layout.TabRow));
        Assert.Null(layout.TabAt(layout.PixelTabColumn - 1, layout.TabRow));
        foreach (var tool in Enum.GetValues<PixelTool>())
        {
            var (column, row, width) = layout.PixelToolCell(tool);
            Assert.Equal(tool.ToString().Length + 2, width);
            Assert.Equal(tool, layout.PixelToolAt(column, row));
            Assert.Equal(tool, layout.PixelToolAt(column + width - 1, row));
            Assert.NotEqual(tool, layout.PixelToolAt(column + width, row));
        }

        Assert.True(layout.IsStamp(layout.StampColumn + 6, layout.StampRow));
        Assert.Null(layout.PixelToolAt(layout.StampColumn, layout.StampRow));
        Assert.True(layout.StampColumn + 7 <= layout.Panel.Right);
        Assert.True(layout.IsPixelsShown(layout.PanelLeft + 7, layout.PixelLayerRow));
        Assert.False(layout.IsPixelsShown(layout.PanelLeft + 8, layout.PixelLayerRow));
        Assert.True(layout.IsClearPixels(layout.ClearPixelsColumn + 13, layout.PixelLayerRow));
        Assert.True(layout.ClearPixelsColumn + 14 <= layout.Panel.Right);
        Assert.True(layout.PaletteHeaderRow > layout.PixelLayerRow);
        Assert.True(layout.PixelHintsTop + 5 <= layout.Panel.Bottom);
    }

    [Fact]
    public void SwatchAt_PixelTab_FollowsThePaletteThere()
    {
        var layout = _layout with { Tab = PanelTab.Pixel };
        var (column, row) = layout.SwatchCell(13);

        Assert.Equal(13, layout.SwatchAt(column, row));
        Assert.NotEqual(_layout.SwatchCell(13), (column, row));
        Assert.Equal(1, layout.PaletteButtonAt(layout.TilesetNextColumn, layout.PaletteSetRow));
    }

    [Fact]
    public void OutTab_Parts_AreFoundAndFitThePanel()
    {
        var layout = _layout with { Tab = PanelTab.Out };

        Assert.Equal(PanelTab.Out, layout.TabAt(layout.OutTabColumn + 4, layout.TabRow));
        Assert.Equal(PanelTab.Pixel, layout.TabAt(layout.OutTabColumn - 2, layout.TabRow));
        Assert.Null(layout.TabAt(layout.OutTabColumn - 1, layout.TabRow));
        Assert.True(layout.OutTabColumn + 5 < layout.Panel.Right);
        Assert.Equal(-1, layout.OutSizeButtonAt(layout.PanelLeft + 2, layout.OutSizeRow));
        Assert.Equal(0, layout.OutSizeButtonAt(layout.OutSizeColumn + 12, layout.OutSizeRow));
        Assert.Equal(1, layout.OutSizeButtonAt(layout.OutNextSizeColumn, layout.OutSizeRow));
        Assert.Equal(1, layout.OutScaleButtonAt(layout.PrePlusColumn, layout.OutScaleRow));
        Assert.True(layout.IsOutCenter(layout.OutCenterColumn + 7, layout.OutPlaceRow));
        foreach (var style in Enum.GetValues<PixelStyle>())
        {
            var (column, width) = layout.OutStyleCell(style);
            Assert.Equal(style.ToString().Length + 2, width);
            Assert.Equal(style, layout.OutStyleAt(column + width - 1, layout.OutStyleRow));
            Assert.NotEqual(style, layout.OutStyleAt(column + width, layout.OutStyleRow));
        }

        Assert.True(layout.IsOutLines(layout.PanelLeft + 15, layout.OutPlaceRow + 1));
        Assert.False(layout.IsOutLines(layout.PanelLeft, layout.OutPlaceRow));
        Assert.True(layout.IsOutEdge(layout.PanelLeft + 5, layout.OutEdgeRow));
        Assert.Equal(2, layout.OutTextAt(layout.OutTextColumn + 15, layout.OutTextRow(2)));
        Assert.Null(layout.OutTextAt(layout.OutTextColumn, layout.OutTextRow(3)));
        Assert.True(layout.OutTextColumn + 16 < layout.Panel.Right);
        Assert.True(layout.OutExportRow > layout.OutTextRow(3) + 1);
        Assert.Equal(ActionButton.OutPng, layout.OutExportAt(layout.PanelLeft + 11, layout.OutExportRow));
        Assert.Null(layout.OutExportAt(layout.PanelLeft + 12, layout.OutExportRow));
        Assert.Equal(ActionButton.OutSvg, layout.OutExportAt(layout.OutSvgColumn + 11, layout.OutExportRow));
        Assert.True(layout.OutHintsTop + 5 <= layout.Panel.Bottom);
    }
}
