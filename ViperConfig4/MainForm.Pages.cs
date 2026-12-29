// ============================================================================
// ViperV4Pro-OpenConfig — 非盈利开源研究项目 / Non-Profit Research Project
// Original Author: Qiye-Theideamaker
// Original Repo:   https://github.com/Qiye-Theideamaker/ViperV4Pro-OpenConfig
// Copyright (c) 2026 Qiye-Theideamaker. All Rights Reserved.
//
// 【严禁商用 · 严禁转载 · 允许署名二次开发】
// 1. 本项目为纯非盈利项目，严禁任何形式的商用、售卖、付费代刷或盈利活动；
// 2. 未经作者书面授权，严禁原样转载、搬运或二次分发本源码及文档；
// 3. 允许二次开发，但必须显著注释来源于原作者 Qiye-Theideamaker 及原仓库，
//    且二次开发产物同样严禁商用盈利。详见仓库根目录 LICENSE。
//
// [STRICTLY NON-COMMERCIAL · NO REPOSTING · ATTRIBUTION REQUIRED]
// Commercial use and unauthorized reposting are prohibited. Derivative works
// are permitted ONLY with clear attribution to Qiye-Theideamaker & the repo
// above, and derivative outputs MUST remain non-commercial. See LICENSE.
// ============================================================================

using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace ViperConfig4
{
    public partial class MainForm
    {
        // 方案 C（Aero Telemetry）统一内容宽度与双栏基准
        const int CARD_W = 1040;
        const int LEFT_COL_W = 592;
        const int RIGHT_COL_X = 608;
        const int RIGHT_COL_W = CARD_W - RIGHT_COL_X; // 432px

        // 专家模式与自由缩放响应式重排所需的容器引用
        Panel _pnlExpertFpsBlock;
        CardPanel _cardFreqHub, _cardPresetHub, _cardFrameSync, _cardDpi, _cardLod, _cardPwr, _cardWinEpp;
        CardPanel _cardFeelAdv, _cardAngle, _cardDyn, _cardRaw, _cardBtnsRo, _cardFwNotice, _cardFwCur, _cardFwUpd;
        CardPanel _cardAppTheme, _cardAppBg, _cardAppAlpha, _cardAppTray, _cardAppSys;
        Panel _fsSepLine;
        Label _lblFsLeftTitle, _lblFsRightTitle;
        Label _lblUsbRateTitle, _lblSensorFpsTitle;
        Label _lblSleepTitle, _lblLowBatTitle;
        readonly Label[] _lblLedTitles = new Label[3];
        readonly Label[] _dpiLblX = new Label[5];
        readonly Label[] _dpiLblY = new Label[5];
        Label _lblLodLiftTitle, _lblLodLandTitle;

        // Page 1 传感器精调标签与调试器引用（供流式排版零遮盖）
        Label _lblDzTitle, _lblDzDesc, _lblLandTitle, _lblLandDesc;
        Button _btnReadLiveTel;
        Label _lblDbgBank, _lblDbgReg, _lblDbgVal;

        // Page 2 动态灵敏度标签引用
        Label _lblDynModeTitle, _lblDynThreshTitle;

        // Page 5 固件页白名单校验与免责条引用
        Label _lblFwDisclaimer, _lblFwUrlTitle, _lblFwRelTitle;
        Button _btnVerifyHardware;

        // Page 0 & Page 6 联动的 Windows「提高指针精确度」控件
        ToggleSwitch _tglWinEppPerf, _tglWinEppSys;
        Label _lblWinEppPerf, _lblWinEppSys;
        Button _btnForceOffEppPerf, _btnForceOffEppSys;

        // Page 6「设置」独立页面控件（外观 + 右下角系统托盘与开机自启 + 系统重置）
        ToggleSwitch _tglAutoAccent;
        Label _lblAutoAccentTitle;
        Button _btnCustomColor, _btnPickBg, _btnClearBg, _btnResetBgTransform, _btnResetWin, _btnResetVisual;
        readonly ThemeSwatchButton[] _themeSwatches = new ThemeSwatchButton[8];
        readonly Button[] _fitModeBtns = new Button[3];
        Label _lblAppBgPath, _lblAppFitTitle, _lblAppZoomTitle, _lblAppOffXTitle, _lblAppOffYTitle;
        Label _lblAppDimTitle, _lblAppCardTitle, _lblAppBorderAlphaTitle, _lblAppCtlAlphaTitle, _lblAppBorderTitle;
        Label _lblAppDimVal, _lblAppCardVal, _lblAppBorderAlphaVal, _lblAppCtlAlphaVal, _lblAppBorderVal, _lblAppZoomVal, _lblAppOffXVal, _lblAppOffYVal;
        SmoothSlider _sldAppDim, _sldAppCard, _sldAppBorderAlpha, _sldAppCtlAlpha, _sldAppBorder, _sldAppZoom, _sldAppOffX, _sldAppOffY;

        // Page 6 右下角系统托盘与 Windows 开机自启控件 + 动画开关与新机验证状态
        ToggleSwitch _tglMinToTray, _tglStartWithWin, _tglStartInTray, _tglUiAnim;
        Label _lblMinToTrayTitle, _lblStartWithWinTitle, _lblStartInTrayTitle, _lblTrayHint, _lblUiAnimTitle, _lblVerifiedDevInfo;
        Button _btnTrayNow, _btnResetVerifiedDevs;

        int MeasureWrappedHeight(string text, Font font, int width, int minH)
        {
            if (string.IsNullOrEmpty(text)) return minH;
            int mw = Math.Max(60, width);
            int h = TextRenderer.MeasureText(text, font, new Size(mw, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + UiTheme.S(4);
            return Math.Max(minH, h);
        }

        void RelayoutAllPages(int availW, int availH, int onlyPage = -1)
        {
            // 严格保证所有内容宽度 <= availW，彻底杜绝水平滚动条、控件重叠与裁切
            int w = Math.Max(UiTheme.S(420), availW);
            int pad = UiTheme.S(16);
            int gap = UiTheme.S(14);
            int innerFullW = Math.Max(UiTheme.S(260), w - pad * 2);

            // ================================================================
            // Page 0: 按真实 DPI 需求动态切换单列全宽 / 双栏 Bento
            // ================================================================
            if (onlyPage < 0 || onlyPage == 0)
            {
            int minLeftW = UiTheme.S(490);
            int minRightW = UiTheme.S(400);
            bool singleCol = (w < minLeftW + gap + minRightW);
            int leftW = singleCol ? w : Math.Max(minLeftW, Math.Min(w - gap - minRightW, (int)(w * 0.56)));
            int rightX = singleCol ? 0 : (leftW + gap);
            int rightW = singleCol ? w : Math.Max(minRightW, w - rightX);

            int leftY = 0;

            if (_cardFreqHub != null)
            {
                _cardFreqHub.Left = 0; _cardFreqHub.Top = leftY; _cardFreqHub.Width = leftW;
                int hdrH = _cardFreqHub.HeaderHeight;
                int freqTitleW;
                using (var fCardTitle = new Font("Microsoft YaHei UI", 10.0f, FontStyle.Bold))
                    freqTitleW = MeasureTextSize(_cardFreqHub.CardTitle, fCardTitle).Width + UiTheme.S(36);
                if (_lblFpsCompare != null)
                {
                    int cmpH = Math.Max(UiTheme.S(22), MeasureTextSize("USB 8000Hz", _lblFpsCompare.Font).Height + UiTheme.S(4));
                    int cmpW = Math.Max(UiTheme.S(110), leftW - freqTitleW - UiTheme.S(20));
                    _lblFpsCompare.Visible = (leftW - freqTitleW > UiTheme.S(130));
                    _lblFpsCompare.SetBounds(leftW - cmpW - pad, Math.Max(2, (hdrH - cmpH) / 2), cmpW, cmpH);
                }

                int cy = _cardFreqHub.ContentTop;
                int usbLblW = (_lblUsbRateTitle != null) ? MeasureTextSize(_lblUsbRateTitle.Text, _lblUsbRateTitle.Font).Width + UiTheme.S(6) : UiTheme.S(84);
                int fpsLblW = (_lblSensorFpsTitle != null) ? MeasureTextSize(_lblSensorFpsTitle.Text, _lblSensorFpsTitle.Font).Width + UiTheme.S(6) : UiTheme.S(84);
                int rLblW = Math.Max(UiTheme.S(82), Math.Max(usbLblW, fpsLblW));
                int rBtnH = Math.Max(UiTheme.S(36), MeasureTextSize("8000 Hz", UiTheme.FontPillBold).Height + UiTheme.S(14));
                bool stackLabelAbove = (leftW - pad * 2 - rLblW - UiTheme.S(8) < UiTheme.S(280));
                int rLeft = stackLabelAbove ? pad : (pad + rLblW + UiTheme.S(8));
                int rowAvailW = Math.Max(UiTheme.S(220), leftW - rLeft - pad);
                int lblH = Math.Max(UiTheme.S(20), MeasureTextSize("回报率", Font).Height + UiTheme.S(2));

                if (stackLabelAbove)
                {
                    if (_lblUsbRateTitle != null) { _lblUsbRateTitle.Visible = true; _lblUsbRateTitle.SetBounds(pad, cy, leftW - pad * 2, lblH); }
                    cy += lblH + UiTheme.S(4);
                }
                else if (_lblUsbRateTitle != null) { _lblUsbRateTitle.Visible = true; _lblUsbRateTitle.SetBounds(pad, cy + Math.Max(0, (rBtnH - lblH) / 2), rLblW, lblH); }

                if (_ratePillBar != null) _ratePillBar.SetBounds(rLeft, cy, rowAvailW, rBtnH);
                cy += rBtnH + UiTheme.S(10);

                if (stackLabelAbove)
                {
                    if (_lblSensorFpsTitle != null) { _lblSensorFpsTitle.Visible = true; _lblSensorFpsTitle.SetBounds(pad, cy, leftW - pad * 2, lblH); }
                    cy += lblH + UiTheme.S(4);
                }
                else if (_lblSensorFpsTitle != null) { _lblSensorFpsTitle.Visible = true; _lblSensorFpsTitle.SetBounds(pad, cy + Math.Max(0, (rBtnH - lblH) / 2), rLblW, lblH); }

                if (_scanPillBar != null) _scanPillBar.SetBounds(rLeft, cy, rowAvailW, rBtnH);
                cy += rBtnH + UiTheme.S(8);

                if (_lblFpsHint != null)
                {
                    int hintW = Math.Max(UiTheme.S(180), leftW - pad * 2);
                    int hintH = MeasureWrappedHeight(_lblFpsHint.Text, _lblFpsHint.Font, hintW, UiTheme.S(20));
                    _lblFpsHint.AutoEllipsis = false;
                    _lblFpsHint.SetBounds(pad, cy, hintW, hintH);
                    cy += hintH;
                }
                if (_pnlExpertFpsBlock != null) _pnlExpertFpsBlock.Visible = false;
                _cardFreqHub.Height = cy + UiTheme.S(12);
                leftY = _cardFreqHub.Bottom + gap;
            }

            if (_cardFrameSync != null)
            {
                _cardFrameSync.Left = 0; _cardFrameSync.Top = leftY; _cardFrameSync.Width = leftW;
                if (_lblSensorMode != null) _lblSensorMode.Visible = false;
                int cy = _cardFrameSync.ContentTop;
                int tglW = UiTheme.S(46), tglH = UiTheme.S(24);
                int titleW = Math.Max(UiTheme.S(140), leftW - pad * 2 - tglW - UiTheme.S(10));
                int titleH = (_lblFsLeftTitle != null) ? MeasureWrappedHeight(_lblFsLeftTitle.Text, _lblFsLeftTitle.Font, titleW, tglH) : tglH;
                if (_lblFsLeftTitle != null) _lblFsLeftTitle.SetBounds(pad, cy, titleW, titleH);
                if (_tglFrameSync != null) _tglFrameSync.SetBounds(leftW - pad - tglW, cy + Math.Max(0, (titleH - tglH) / 2), tglW, tglH);
                cy += Math.Max(titleH, tglH) + UiTheme.S(6);

                if (_lblFsPersist != null)
                {
                    int descW = Math.Max(UiTheme.S(180), leftW - pad * 2);
                    int persistH = MeasureWrappedHeight(_lblFsPersist.Text, _lblFsPersist.Font, descW, UiTheme.S(20));
                    _lblFsPersist.AutoEllipsis = false;
                    _lblFsPersist.SetBounds(pad, cy, descW, persistH);
                    cy += persistH;
                }
                if (_fsSepLine != null) _fsSepLine.Visible = false;
                if (_lblFsRightTitle != null) _lblFsRightTitle.Visible = false;
                if (_lbl16kPersist != null) _lbl16kPersist.Visible = false;
                if (_tglOc16k != null) _tglOc16k.Visible = false;
                _cardFrameSync.Height = cy + UiTheme.S(12);
                leftY = _cardFrameSync.Bottom + gap;
            }

            if (_cardPresetHub != null)
            {
                _cardPresetHub.Left = 0; _cardPresetHub.Top = leftY; _cardPresetHub.Width = leftW;
                int cy = _cardPresetHub.ContentTop;
                int innerW = Math.Max(UiTheme.S(200), leftW - pad * 2);
                int pGap = UiTheme.S(10);
                bool oneColPreset = (innerW < UiTheme.S(430));
                int cols = oneColPreset ? 1 : 2;
                int pCardW = oneColPreset ? innerW : (innerW - pGap) / 2;
                int pCardH = UiTheme.S(78);
                for (int i = 0; i < 4; i++)
                    if (_presetBtns[i] != null) pCardH = Math.Max(pCardH, _presetBtns[i].MeasureRecommendedHeight(pCardW));
                for (int i = 0; i < 4; i++)
                {
                    if (_presetBtns[i] == null) continue;
                    int col = i % cols, row = i / cols;
                    _presetBtns[i].SetBounds(pad + col * (pCardW + pGap), cy + row * (pCardH + pGap), pCardW, pCardH);
                }
                int rows = oneColPreset ? 4 : 2;
                _cardPresetHub.Height = cy + rows * pCardH + (rows - 1) * pGap + UiTheme.S(12);
                leftY = _cardPresetHub.Bottom + gap;
            }

            int rightY = singleCol ? leftY : 0;

            if (_cardDpi != null)
            {
                _cardDpi.Left = rightX; _cardDpi.Top = rightY; _cardDpi.Width = rightW;
                int cy = _cardDpi.ContentTop;
                int btnH = Math.Max(UiTheme.S(26), (_btnAddStage != null ? MeasureTextSize(_btnAddStage.Text, _btnAddStage.Font).Height + UiTheme.S(10) : UiTheme.S(26)));
                int delW = (_btnDelStage != null) ? Math.Max(UiTheme.S(70), MeasureTextSize(_btnDelStage.Text, _btnDelStage.Font).Width + UiTheme.S(18)) : UiTheme.S(72);
                int addW = (_btnAddStage != null) ? Math.Max(UiTheme.S(70), MeasureTextSize(_btnAddStage.Text, _btnAddStage.Font).Width + UiTheme.S(18)) : UiTheme.S(72);
                if (_chkSplitXY != null) _chkSplitXY.Location = new Point(pad, cy + UiTheme.S(2));
                if (_chkDpiStep1 != null && _chkSplitXY != null) _chkDpiStep1.Location = new Point(_chkSplitXY.Right + UiTheme.S(12), cy + UiTheme.S(2));
                int chkRight = (_chkDpiStep1 != null) ? _chkDpiStep1.Right : UiTheme.S(180);
                int btnTop = (rightW - pad - delW - UiTheme.S(8) - addW < chkRight + UiTheme.S(8))
                    ? (cy + Math.Max(UiTheme.S(24), _chkSplitXY != null ? _chkSplitXY.Height : UiTheme.S(22)) + UiTheme.S(6))
                    : cy;
                if (_btnDelStage != null) _btnDelStage.SetBounds(rightW - pad - delW, btnTop, delW, btnH);
                if (_btnAddStage != null) _btnAddStage.SetBounds(rightW - pad - delW - UiTheme.S(8) - addW, btnTop, addW, btnH);

                cy = Math.Max(_btnDelStage != null ? _btnDelStage.Bottom : cy + btnH, _chkSplitXY != null ? _chkSplitXY.Bottom : cy + UiTheme.S(24)) + UiTheme.S(8);
                int rowW = rightW - pad * 2 + UiTheme.S(4);
                int sampleNumH = (_dpiX[0] != null) ? _dpiX[0].Height : UiTheme.S(24);
                int sampleRadH = (_dpiRadios[0] != null) ? _dpiRadios[0].Height : UiTheme.S(22);
                int rowH = Math.Max(UiTheme.S(34), Math.Max(sampleNumH, sampleRadH) + UiTheme.S(8));
                int rowStep = rowH + UiTheme.S(4);
                int radW = (_dpiRadios[0] != null) ? (MeasureTextSize(L("档位5", "S5"), _dpiRadios[0].Font).Width + UiTheme.S(28)) : UiTheme.S(68);
                int lblW = (_dpiLblX[0] != null) ? (MeasureTextSize("X:", _dpiLblX[0].Font).Width + UiTheme.S(4)) : UiTheme.S(22);
                int numW = Math.Max(UiTheme.S(70), Math.Min(UiTheme.S(142), (rowW - radW - lblW * 2 - UiTheme.S(38)) / 2));
                int xLx = UiTheme.S(8) + radW + UiTheme.S(6), xNx = xLx + lblW + UiTheme.S(2), xLy = xNx + numW + UiTheme.S(10), xNy = xLy + lblW + UiTheme.S(2);
                for (int i = 0; i < 5; i++)
                {
                    if (_dpiRows[i] == null) continue;
                    _dpiRows[i].SetBounds(pad - UiTheme.S(2), cy + i * rowStep, rowW, rowH);
                    if (_dpiRadios[i] != null) _dpiRadios[i].SetBounds(UiTheme.S(8), Math.Max(2, (rowH - sampleRadH) / 2), radW, sampleRadH);
                    if (_dpiLblX[i] != null) { _dpiLblX[i].Left = xLx; _dpiLblX[i].Top = Math.Max(2, (rowH - _dpiLblX[i].Height) / 2); }
                    if (_dpiX[i] != null) { _dpiX[i].Left = xNx; _dpiX[i].Width = numW; _dpiX[i].Top = Math.Max(2, (rowH - sampleNumH) / 2); }
                    if (_dpiLblY[i] != null) { _dpiLblY[i].Left = xLy; _dpiLblY[i].Top = Math.Max(2, (rowH - _dpiLblY[i].Height) / 2); }
                    if (_dpiY[i] != null) { _dpiY[i].Left = xNy; _dpiY[i].Width = numW; _dpiY[i].Top = Math.Max(2, (rowH - sampleNumH) / 2); }
                }
                int activeStages = Math.Max(1, Math.Min(5, _stageCount));
                _cardDpi.Height = cy + activeStages * rowStep + UiTheme.S(10);
                rightY = _cardDpi.Bottom + gap;
            }

            if (_cardLod != null)
            {
                _cardLod.Left = rightX; _cardLod.Top = rightY; _cardLod.Width = rightW;
                int cy = _cardLod.ContentTop;
                if (_radLodSym != null) _radLodSym.Location = new Point(pad, cy);
                if (_radLodAsym != null && _radLodSym != null) _radLodAsym.Location = new Point(_radLodSym.Right + UiTheme.S(16), cy);
                cy += Math.Max(UiTheme.S(24), _radLodSym != null ? _radLodSym.Height : UiTheme.S(22)) + UiTheme.S(8);

                int titleW = Math.Max(UiTheme.S(64), Math.Max(_lblLodLiftTitle != null ? MeasureTextSize(_lblLodLiftTitle.Text, _lblLodLiftTitle.Font).Width : UiTheme.S(64), _lblLodLandTitle != null ? MeasureTextSize(_lblLodLandTitle.Text, _lblLodLandTitle.Font).Width : UiTheme.S(64)) + UiTheme.S(8));
                Font lodValFont = (_lblLodLiftVal != null) ? _lblLodLiftVal.Font : Font;
                Size valSz = MeasureTextSize(L("26 级 (≈3.0mm)", "Lv.26 (~3.0mm)"), lodValFont);
                int valW = Math.Max(UiTheme.S(120), valSz.Width + UiTheme.S(12));
                int valH = Math.Max(UiTheme.S(22), valSz.Height + UiTheme.S(4));
                int sldH = SmoothSlider.RecommendedHeight(true);
                int lodRowH = Math.Max(sldH, valH) + UiTheme.S(4);
                int sldX = pad + titleW + UiTheme.S(6), valLeft = rightW - pad - valW, sldW = Math.Max(UiTheme.S(76), valLeft - sldX - UiTheme.S(8));

                if (_cmbLodPreset != null) { _cmbLodPreset.Location = new Point(pad, cy); _cmbLodPreset.Width = Math.Min(UiTheme.S(340), Math.Max(UiTheme.S(200), rightW - pad * 2)); }
                if (_lblLodLiftTitle != null) _lblLodLiftTitle.SetBounds(pad, cy + (lodRowH - valH) / 2, titleW, valH);
                if (_sldLodLift != null) _sldLodLift.SetBounds(sldX, cy + (lodRowH - sldH) / 2, sldW, sldH);
                if (_lblLodLiftVal != null) _lblLodLiftVal.SetBounds(valLeft, cy + (lodRowH - valH) / 2, valW, valH);
                cy += lodRowH + UiTheme.S(4);

                if (_lblLodLandTitle != null) _lblLodLandTitle.SetBounds(pad, cy + (lodRowH - valH) / 2, titleW, valH);
                if (_sldLodLand != null) _sldLodLand.SetBounds(sldX, cy + (lodRowH - sldH) / 2, sldW, sldH);
                if (_lblLodLandVal != null) _lblLodLandVal.SetBounds(valLeft, cy + (lodRowH - valH) / 2, valW, valH);
                cy += lodRowH;

                _cardLod.Height = cy + UiTheme.S(10);
                rightY = _cardLod.Bottom + gap;
            }

            if (_cardPwr != null)
            {
                _cardPwr.Left = rightX; _cardPwr.Top = rightY; _cardPwr.Width = rightW;
                int cy = _cardPwr.ContentTop;
                int numH = (_numSleep != null) ? _numSleep.Height : UiTheme.S(24);
                int pwrNumW = UiTheme.S(86);
                if (_lblSleepTitle != null && _numSleep != null)
                {
                    _lblSleepTitle.Location = new Point(pad, cy + Math.Max(0, (numH - _lblSleepTitle.Height) / 2));
                    _numSleep.SetBounds(_lblSleepTitle.Right + UiTheme.S(6), cy, pwrNumW, numH);
                }
                if (_lblLowBatTitle != null && _numLowBat != null && _numSleep != null)
                {
                    int needRight = _numSleep.Right + UiTheme.S(16) + _lblLowBatTitle.Width + UiTheme.S(6) + pwrNumW;
                    if (needRight > rightW - pad)
                    {
                        cy += numH + UiTheme.S(8);
                        _lblLowBatTitle.Location = new Point(pad, cy + Math.Max(0, (numH - _lblLowBatTitle.Height) / 2));
                        _numLowBat.SetBounds(_lblLowBatTitle.Right + UiTheme.S(6), cy, pwrNumW, numH);
                    }
                    else
                    {
                        _lblLowBatTitle.Location = new Point(_numSleep.Right + UiTheme.S(16), cy + Math.Max(0, (numH - _lblLowBatTitle.Height) / 2));
                        _numLowBat.SetBounds(_lblLowBatTitle.Right + UiTheme.S(6), cy, pwrNumW, numH);
                    }
                }
                _cardPwr.Height = cy + numH + UiTheme.S(14);
                rightY = _cardPwr.Bottom + gap;
            }

            if (_cardWinEpp != null)
            {
                _cardWinEpp.Left = rightX; _cardWinEpp.Top = rightY; _cardWinEpp.Width = rightW;
                int cy = _cardWinEpp.ContentTop;
                int tglW = UiTheme.S(46), tglH = UiTheme.S(24);
                int btnH = Math.Max(UiTheme.S(28), MeasureTextSize("强行关闭", Font).Height + UiTheme.S(10));
                int forceW = (_btnForceOffEppPerf != null) ? Math.Max(UiTheme.S(84), MeasureTextSize(_btnForceOffEppPerf.Text, _btnForceOffEppPerf.Font).Width + UiTheme.S(18)) : UiTheme.S(86);
                if (_tglWinEppPerf != null) _tglWinEppPerf.SetBounds(rightW - pad - tglW, cy + Math.Max(0, (btnH - tglH) / 2), tglW, tglH);
                if (_btnForceOffEppPerf != null) _btnForceOffEppPerf.SetBounds(rightW - pad - tglW - UiTheme.S(8) - forceW, cy, forceW, btnH);
                int eppRight = (_btnForceOffEppPerf != null && _btnForceOffEppPerf.Visible) ? (_btnForceOffEppPerf.Left - UiTheme.S(8)) : (rightW - pad - tglW - UiTheme.S(8));
                int eppW = Math.Max(UiTheme.S(120), eppRight - pad);
                int eppH = (_lblWinEppPerf != null) ? MeasureWrappedHeight(_lblWinEppPerf.Text, _lblWinEppPerf.Font, eppW, btnH) : btnH;
                if (_lblWinEppPerf != null) _lblWinEppPerf.SetBounds(pad, cy, eppW, eppH);
                _cardWinEpp.Height = cy + Math.Max(btnH, eppH) + UiTheme.S(12);
            }
            } // end Page 0

            // ================================================================
            // Page 1: 传感器精调（全流式 curY 累加 · 零遮盖零切字）
            // ================================================================
            if (onlyPage < 0 || onlyPage == 1)
            {
            int p1Y = 0;
            if (_cardFeelAdv != null)
            {
                _cardFeelAdv.Left = 0; _cardFeelAdv.Top = p1Y; _cardFeelAdv.Width = w;
                int cy = _cardFeelAdv.ContentTop;
                int btnH = Math.Max(UiTheme.S(28), MeasureTextSize("一键恢复 V4P 原厂基线", Font).Height + UiTheme.S(10));
                int rstW = (_btnRestoreSensor != null) ? Math.Max(UiTheme.S(168), MeasureTextSize(_btnRestoreSensor.Text, _btnRestoreSensor.Font).Width + UiTheme.S(22)) : UiTheme.S(190);
                int devW = (_btnToggleDev != null) ? Math.Max(UiTheme.S(124), MeasureTextSize(_btnToggleDev.Text, _btnToggleDev.Font).Width + UiTheme.S(22)) : 0;
                int btnsTotalW = rstW + (devW > 0 ? devW + UiTheme.S(8) : 0);

                if (innerFullW >= btnsTotalW + UiTheme.S(240))
                {
                    int noticeW = innerFullW - btnsTotalW - UiTheme.S(12);
                    int nh = (_lblHookNotice != null) ? MeasureWrappedHeight(_lblHookNotice.Text, _lblHookNotice.Font, noticeW, btnH) : btnH;
                    if (_lblHookNotice != null) _lblHookNotice.SetBounds(pad, cy, noticeW, nh);
                    if (_btnRestoreSensor != null) _btnRestoreSensor.SetBounds(w - pad - rstW, cy, rstW, btnH);
                    if (_btnToggleDev != null) _btnToggleDev.SetBounds(w - pad - rstW - UiTheme.S(8) - devW, cy, devW, btnH);
                    cy += Math.Max(btnH, nh) + UiTheme.S(10);
                }
                else
                {
                    if (_lblHookNotice != null)
                    {
                        int nh = MeasureWrappedHeight(_lblHookNotice.Text, _lblHookNotice.Font, innerFullW, UiTheme.S(20));
                        _lblHookNotice.SetBounds(pad, cy, innerFullW, nh);
                        cy += nh + UiTheme.S(6);
                    }
                    int bx = pad;
                    if (_btnToggleDev != null) { _btnToggleDev.SetBounds(bx, cy, devW, btnH); bx = _btnToggleDev.Right + UiTheme.S(8); }
                    if (_btnRestoreSensor != null) _btnRestoreSensor.SetBounds(bx, cy, rstW, btnH);
                    cy += btnH + UiTheme.S(10);
                }

                int sldFullH = SmoothSlider.RecommendedHeight(false);
                Action<Label, Label, Label, SmoothSlider> placeSliderBlock = (lblTitle, lblDesc, lblVal, sld) => {
                    int valW = (lblVal != null) ? Math.Max(UiTheme.S(180), MeasureTextSize(lblVal.Text + "   ", lblVal.Font).Width + UiTheme.S(12)) : UiTheme.S(200);
                    valW = Math.Min(valW, innerFullW / 2);
                    int tH = (lblTitle != null) ? Math.Max(UiTheme.S(20), MeasureTextSize(lblTitle.Text, lblTitle.Font).Height + UiTheme.S(2)) : UiTheme.S(20);
                    int tW = (lblTitle != null) ? MeasureTextSize(lblTitle.Text, lblTitle.Font).Width + UiTheme.S(8) : UiTheme.S(80);
                    if (lblTitle != null) lblTitle.SetBounds(pad, cy, tW, tH);
                    if (lblVal != null) lblVal.SetBounds(w - pad - valW, cy, valW, tH);
                    int descAvail = (w - pad - valW) - (pad + tW + UiTheme.S(8));
                    int descNeed = (lblDesc != null) ? MeasureTextSize(lblDesc.Text, lblDesc.Font).Width + UiTheme.S(6) : 0;
                    if (lblDesc != null)
                    {
                        if (descAvail >= descNeed)
                        {
                            lblDesc.SetBounds(pad + tW + UiTheme.S(6), cy + Math.Max(0, (tH - lblDesc.Height) / 2), descAvail, tH);
                            cy += tH + UiTheme.S(4);
                        }
                        else
                        {
                            cy += tH + UiTheme.S(2);
                            int dh = MeasureWrappedHeight(lblDesc.Text, lblDesc.Font, innerFullW, UiTheme.S(18));
                            lblDesc.SetBounds(pad, cy, innerFullW, dh);
                            cy += dh + UiTheme.S(3);
                        }
                    }
                    else cy += tH + UiTheme.S(4);

                    if (sld != null)
                    {
                        sld.SetBounds(pad, cy, innerFullW, sldFullH);
                        cy += sldFullH + UiTheme.S(10);
                    }
                };

                placeSliderBlock(_lblDzTitle, _lblDzDesc, _lblDzVal, _sldDeadzone);
                placeSliderBlock(_lblLandTitle, _lblLandDesc, _lblLandVal, _sldLanding);

                // 3 个复选框按实测宽度流式排布，窄窗自动折行
                int chkH = Math.Max(UiTheme.S(22), (_chkDisableRest != null ? _chkDisableRest.Height : UiTheme.S(20)) + UiTheme.S(2));
                CheckBox[] chks = new[] { _chkDisableRest, _chkAngleSnap, _chkDownshift };
                int cx = pad;
                for (int ci = 0; ci < chks.Length; ci++)
                {
                    var cb = chks[ci];
                    if (cb == null) continue;
                    int cw = MeasureTextSize(cb.Text, cb.Font).Width + UiTheme.S(28);
                    if (cx > pad && cx + cw > w - pad) { cx = pad; cy += chkH + UiTheme.S(6); }
                    cb.Location = new Point(cx, cy);
                    cx += cw + UiTheme.S(16);
                }
                cy += chkH;
                _cardFeelAdv.Height = cy + UiTheme.S(12);
                p1Y = _cardFeelAdv.Bottom + gap;
            }

            if (_cardLiveCheck != null)
            {
                _cardLiveCheck.Left = 0; _cardLiveCheck.Top = p1Y; _cardLiveCheck.Width = w;
                int cy = _cardLiveCheck.ContentTop;
                int btnH = Math.Max(UiTheme.S(32), MeasureTextSize("读回实时寄存器", Font).Height + UiTheme.S(12));
                int copyW = (_btnCopyLiveRegs != null) ? Math.Max(UiTheme.S(92), MeasureTextSize(_btnCopyLiveRegs.Text, _btnCopyLiveRegs.Font).Width + UiTheme.S(22)) : UiTheme.S(96);
                if (_btnReadLiveRegs != null) _btnReadLiveRegs.SetBounds(pad, cy, Math.Max(UiTheme.S(160), innerFullW - copyW - UiTheme.S(10)), btnH);
                if (_btnCopyLiveRegs != null) _btnCopyLiveRegs.SetBounds(w - pad - copyW, cy, copyW, btnH);
                cy += btnH + UiTheme.S(8);

                bool sideBySide = (innerFullW >= UiTheme.S(580));
                if (sideBySide)
                {
                    int colGap = UiTheme.S(10), colW = (innerFullW - colGap) / 2;
                    int hL = (_lblLiveRegsCol != null) ? Math.Max(UiTheme.S(64), MeasureWrappedHeight(_lblLiveRegsCol.Text, _lblLiveRegsCol.Font, colW - UiTheme.S(16), UiTheme.S(54)) + UiTheme.S(14)) : UiTheme.S(64);
                    int hR = (_lblPersistRegsCol != null) ? Math.Max(UiTheme.S(64), MeasureWrappedHeight(_lblPersistRegsCol.Text, _lblPersistRegsCol.Font, colW - UiTheme.S(16), UiTheme.S(54)) + UiTheme.S(14)) : UiTheme.S(64);
                    int colH = Math.Max(hL, hR);
                    if (_lblLiveRegsCol != null) _lblLiveRegsCol.SetBounds(pad, cy, colW, colH);
                    if (_lblPersistRegsCol != null) _lblPersistRegsCol.SetBounds(pad + colW + colGap, cy, innerFullW - colW - colGap, colH);
                    cy += colH + UiTheme.S(8);
                }
                else
                {
                    if (_lblLiveRegsCol != null)
                    {
                        int hL = Math.Max(UiTheme.S(58), MeasureWrappedHeight(_lblLiveRegsCol.Text, _lblLiveRegsCol.Font, innerFullW - UiTheme.S(16), UiTheme.S(48)) + UiTheme.S(14));
                        _lblLiveRegsCol.SetBounds(pad, cy, innerFullW, hL);
                        cy += hL + UiTheme.S(6);
                    }
                    if (_lblPersistRegsCol != null)
                    {
                        int hR = Math.Max(UiTheme.S(58), MeasureWrappedHeight(_lblPersistRegsCol.Text, _lblPersistRegsCol.Font, innerFullW - UiTheme.S(16), UiTheme.S(48)) + UiTheme.S(14));
                        _lblPersistRegsCol.SetBounds(pad, cy, innerFullW, hR);
                        cy += hR + UiTheme.S(8);
                    }
                }
                if (_lblAsyncSafetyHint != null)
                {
                    int hh = MeasureWrappedHeight(_lblAsyncSafetyHint.Text, _lblAsyncSafetyHint.Font, innerFullW, UiTheme.S(30)) + UiTheme.S(6);
                    _lblAsyncSafetyHint.SetBounds(pad, cy, innerFullW, hh);
                    cy += hh;
                }
                _cardLiveCheck.Height = cy + UiTheme.S(16);
                p1Y = _cardLiveCheck.Bottom + gap;
            }

            if (_cardLed != null)
            {
                _cardLed.Left = 0; _cardLed.Top = p1Y; _cardLed.Width = w;
                int cy = _cardLed.ContentTop;
                int lblH = Math.Max(UiTheme.S(20), (_lblLedTitles[0] != null ? _lblLedTitles[0].Height : UiTheme.S(18)) + UiTheme.S(2));
                int cmbH = (_cmbLeds[0] != null) ? _cmbLeds[0].Height : UiTheme.S(28);
                bool stackLed = (innerFullW < UiTheme.S(500));
                if (!stackLed)
                {
                    int lGap = UiTheme.S(14);
                    int ledColW = Math.Max(UiTheme.S(130), (innerFullW - lGap * 2) / 3);
                    for (int i = 0; i < 3; i++)
                    {
                        int lx = pad + i * (ledColW + lGap);
                        int lw = (i == 2) ? (w - pad - lx) : ledColW;
                        if (_lblLedTitles[i] != null) _lblLedTitles[i].Location = new Point(lx, cy);
                        if (_cmbLeds[i] != null) _cmbLeds[i].SetBounds(lx, cy + lblH + UiTheme.S(4), lw, cmbH);
                    }
                    cy += lblH + UiTheme.S(4) + cmbH;
                }
                else
                {
                    for (int i = 0; i < 3; i++)
                    {
                        if (_lblLedTitles[i] != null) _lblLedTitles[i].Location = new Point(pad, cy);
                        cy += lblH + UiTheme.S(2);
                        if (_cmbLeds[i] != null) _cmbLeds[i].SetBounds(pad, cy, innerFullW, cmbH);
                        cy += cmbH + UiTheme.S(8);
                    }
                }
                _cardLed.Height = cy + UiTheme.S(12);
                p1Y = _cardLed.Bottom + gap;
            }

            if (_cardTel != null)
            {
                _cardTel.Left = 0; _cardTel.Top = p1Y; _cardTel.Width = w;
                int cy = _cardTel.ContentTop;
                int btnH = Math.Max(UiTheme.S(28), (_btnReadLiveTel != null ? MeasureTextSize(_btnReadLiveTel.Text, _btnReadLiveTel.Font).Height + UiTheme.S(10) : UiTheme.S(28)));
                int btnW = (_btnReadLiveTel != null) ? Math.Max(UiTheme.S(110), MeasureTextSize(_btnReadLiveTel.Text, _btnReadLiveTel.Font).Width + UiTheme.S(20)) : UiTheme.S(118);
                if (innerFullW >= btnW + UiTheme.S(240))
                {
                    int rw = innerFullW - btnW - UiTheme.S(10);
                    int rh = (_lblSensorRegs != null) ? MeasureWrappedHeight(_lblSensorRegs.Text, _lblSensorRegs.Font, rw, btnH) : btnH;
                    if (_lblSensorRegs != null) _lblSensorRegs.SetBounds(pad, cy, rw, rh);
                    if (_btnReadLiveTel != null) _btnReadLiveTel.SetBounds(w - pad - btnW, cy, btnW, btnH);
                    cy += Math.Max(btnH, rh);
                }
                else
                {
                    if (_lblSensorRegs != null)
                    {
                        int rh = MeasureWrappedHeight(_lblSensorRegs.Text, _lblSensorRegs.Font, innerFullW, UiTheme.S(22));
                        _lblSensorRegs.SetBounds(pad, cy, innerFullW, rh);
                        cy += rh + UiTheme.S(6);
                    }
                    if (_btnReadLiveTel != null) { _btnReadLiveTel.SetBounds(pad, cy, btnW, btnH); cy += btnH; }
                }
                _cardTel.Height = cy + UiTheme.S(12);
                if (_cardTel.Visible) p1Y = _cardTel.Bottom + gap;
            }

            if (_cardDbg != null)
            {
                _cardDbg.Left = 0; _cardDbg.Top = p1Y; _cardDbg.Width = w;
                int cy = _cardDbg.ContentTop;
                int ctlH = Math.Max(UiTheme.S(28), (_numDbgBank != null ? _numDbgBank.Height + UiTheme.S(4) : UiTheme.S(28)));
                int x = pad;
                Action<Control, int> flowDbg = (ctl, cw) => {
                    if (ctl == null) return;
                    if (x + cw > w - pad && x > pad) { x = pad; cy += ctlH + UiTheme.S(8); }
                    ctl.SetBounds(x, cy + Math.Max(0, (ctlH - ctl.Height) / 2), cw, ctl.Height);
                    x += cw + UiTheme.S(8);
                };
                if (_lblDbgBank != null) flowDbg(_lblDbgBank, _lblDbgBank.Width);
                if (_numDbgBank != null) flowDbg(_numDbgBank, UiTheme.S(60));
                if (_lblDbgReg != null) flowDbg(_lblDbgReg, _lblDbgReg.Width);
                if (_numDbgReg != null) flowDbg(_numDbgReg, UiTheme.S(68));
                if (_lblDbgVal != null) flowDbg(_lblDbgVal, _lblDbgVal.Width);
                if (_numDbgVal != null) flowDbg(_numDbgVal, UiTheme.S(68));
                if (_btnDbgRead != null) { _btnDbgRead.Height = ctlH; flowDbg(_btnDbgRead, UiTheme.S(70)); }
                if (_chkDbgUnlockWrite != null) flowDbg(_chkDbgUnlockWrite, MeasureTextSize(_chkDbgUnlockWrite.Text, _chkDbgUnlockWrite.Font).Width + UiTheme.S(24));
                if (_btnDbgWrite != null) { _btnDbgWrite.Height = ctlH; flowDbg(_btnDbgWrite, UiTheme.S(70)); }
                if (_lblDbgOut != null) { _lblDbgOut.Height = ctlH; flowDbg(_lblDbgOut, UiTheme.S(180)); }
                _cardDbg.Height = cy + ctlH + UiTheme.S(12);
            }
            } // end Page 1

            // ================================================================
            // Page 2: 动态与角度（全流式 + 曲线画布自适应拉伸）
            // ================================================================
            if (onlyPage < 0 || onlyPage == 2)
            {
            int p2Y = 0;
            if (_cardAngle != null)
            {
                _cardAngle.Left = 0; _cardAngle.Top = p2Y; _cardAngle.Width = w;
                int cy = _cardAngle.ContentTop;
                int sldH = SmoothSlider.RecommendedHeight(false);
                int zeroW = (_btnAngleZero != null) ? Math.Max(UiTheme.S(104), MeasureTextSize(_btnAngleZero.Text, _btnAngleZero.Font).Width + UiTheme.S(20)) : UiTheme.S(118);
                int valW = UiTheme.S(78);
                int btnH = Math.Max(UiTheme.S(30), MeasureTextSize("归零 (0°)", Font).Height + UiTheme.S(10));
                int sldW = Math.Max(UiTheme.S(180), innerFullW - zeroW - valW - UiTheme.S(20));
                if (_sldAngle != null) _sldAngle.SetBounds(pad, cy, sldW, sldH);
                if (_lblAngleVal != null) _lblAngleVal.SetBounds(pad + sldW + UiTheme.S(10), cy + Math.Max(0, (sldH - UiTheme.S(34)) / 2), valW, UiTheme.S(34));
                if (_btnAngleZero != null) _btnAngleZero.SetBounds(w - pad - zeroW, cy + Math.Max(0, (sldH - btnH) / 2), zeroW, btnH);
                _cardAngle.Height = cy + sldH + UiTheme.S(12);
                p2Y = _cardAngle.Bottom + gap;
            }
            if (_cardDyn != null)
            {
                _cardDyn.Left = 0; _cardDyn.Top = p2Y; _cardDyn.Width = w;
                int cy = _cardDyn.ContentTop;
                int rowH = Math.Max(UiTheme.S(30), _cmbDynMode != null ? _cmbDynMode.Height + UiTheme.S(2) : UiTheme.S(30));
                int x = pad;
                Action<Control, int> flowDyn = (ctl, cw) => {
                    if (ctl == null) return;
                    if (x + cw > w - pad && x > pad) { x = pad; cy += rowH + UiTheme.S(8); }
                    ctl.SetBounds(x, cy + Math.Max(0, (rowH - ctl.Height) / 2), cw, ctl.Height);
                    x += cw + UiTheme.S(10);
                };
                if (_chkDynEn != null) flowDyn(_chkDynEn, MeasureTextSize(_chkDynEn.Text, _chkDynEn.Font).Width + UiTheme.S(26));
                if (_lblDynModeTitle != null) flowDyn(_lblDynModeTitle, _lblDynModeTitle.Width);
                if (_cmbDynMode != null) flowDyn(_cmbDynMode, UiTheme.S(190));
                if (_lblDynThreshTitle != null) flowDyn(_lblDynThreshTitle, _lblDynThreshTitle.Width);
                if (_numDynThresh != null) flowDyn(_numDynThresh, UiTheme.S(86));
                if (_btnCurveFlat != null)
                {
                    int fw = Math.Max(UiTheme.S(104), MeasureTextSize(_btnCurveFlat.Text, _btnCurveFlat.Font).Width + UiTheme.S(20));
                    _btnCurveFlat.Height = rowH;
                    if (w - pad - fw >= x) _btnCurveFlat.SetBounds(w - pad - fw, cy, fw, rowH);
                    else { cy += rowH + UiTheme.S(8); _btnCurveFlat.SetBounds(pad, cy, fw, rowH); }
                }
                cy += rowH + UiTheme.S(10);
                int canvasH = Math.Max(UiTheme.S(260), availH - p2Y - cy - UiTheme.S(22));
                if (_curveCanvas != null) _curveCanvas.SetBounds(pad, cy, innerFullW, canvasH);
                _cardDyn.Height = cy + canvasH + UiTheme.S(14);
            }
            } // end Page 2

            // ================================================================
            // Page 3: 按键与宏
            // ================================================================
            if (onlyPage < 0 || onlyPage == 3)
                RelayoutKeysAndMacrosPage(w);

            // ================================================================
            // Page 4: 8K 实测与配对（全流式）
            // ================================================================
            if (onlyPage < 0 || onlyPage == 4)
            {
            int p4Y = 0;
            if (_cardRaw != null)
            {
                _cardRaw.Left = 0; _cardRaw.Top = p4Y; _cardRaw.Width = w;
                int cy = _cardRaw.ContentTop;
                int btnH = Math.Max(UiTheme.S(28), MeasureTextSize("清零统计", Font).Height + UiTheme.S(10));
                int rstW = (_btnRawReset != null) ? Math.Max(UiTheme.S(92), MeasureTextSize(_btnRawReset.Text, _btnRawReset.Font).Width + UiTheme.S(20)) : UiTheme.S(102);
                if (_chkRawMeasure != null) _chkRawMeasure.Location = new Point(pad, cy + UiTheme.S(3));
                if (_btnRawReset != null) _btnRawReset.SetBounds(w - pad - rstW, cy, rstW, btnH);
                cy += Math.Max(btnH, _chkRawMeasure != null ? _chkRawMeasure.Height + UiTheme.S(4) : btnH) + UiTheme.S(6);
                if (_lblRawStats != null)
                {
                    int sh = MeasureWrappedHeight(_lblRawStats.Text, _lblRawStats.Font, innerFullW, UiTheme.S(24));
                    _lblRawStats.SetBounds(pad, cy, innerFullW, sh);
                    cy += sh + UiTheme.S(8);
                }
                int graphH = UiTheme.S(168);
                if (_timingGraph != null) { _timingGraph.SetBounds(pad, cy, innerFullW, graphH); cy += graphH; }
                _cardRaw.Height = cy + UiTheme.S(12);
                p4Y = _cardRaw.Bottom + gap;
            }
            if (_cardMatcher != null)
            {
                _cardMatcher.Left = 0; _cardMatcher.Top = p4Y; _cardMatcher.Width = w;
                int cy = _cardMatcher.ContentTop;
                int btnW = (_btnOpenMatcher != null) ? Math.Max(UiTheme.S(172), MeasureTextSize(_btnOpenMatcher.Text, _btnOpenMatcher.Font).Width + UiTheme.S(24)) : UiTheme.S(186);
                int btnH = Math.Max(UiTheme.S(42), MeasureTextSize("启动", Font).Height + UiTheme.S(18));
                if (innerFullW >= btnW + UiTheme.S(220))
                {
                    int hw = innerFullW - btnW - UiTheme.S(14);
                    int hh = (_lblMatcherHint != null) ? MeasureWrappedHeight(_lblMatcherHint.Text, _lblMatcherHint.Font, hw, btnH) : btnH;
                    if (_lblMatcherHint != null) _lblMatcherHint.SetBounds(pad, cy, hw, hh);
                    if (_btnOpenMatcher != null) _btnOpenMatcher.SetBounds(w - pad - btnW, cy + Math.Max(0, (hh - btnH) / 2), btnW, btnH);
                    cy += Math.Max(btnH, hh);
                }
                else
                {
                    if (_lblMatcherHint != null)
                    {
                        int hh = MeasureWrappedHeight(_lblMatcherHint.Text, _lblMatcherHint.Font, innerFullW, UiTheme.S(36));
                        _lblMatcherHint.SetBounds(pad, cy, innerFullW, hh);
                        cy += hh + UiTheme.S(8);
                    }
                    if (_btnOpenMatcher != null) { _btnOpenMatcher.SetBounds(pad, cy, btnW, btnH); cy += btnH; }
                }
                _cardMatcher.Height = cy + UiTheme.S(12);
                p4Y = _cardMatcher.Bottom + gap;
            }
            if (_cardBtnsRo != null)
            {
                _cardBtnsRo.Left = 0; _cardBtnsRo.Top = p4Y; _cardBtnsRo.Width = w;
                int cy = _cardBtnsRo.ContentTop;
                int lvH = UiTheme.S(172);
                if (_lvButtons != null) { _lvButtons.SetBounds(pad, cy, innerFullW, lvH); cy += lvH; }
                _cardBtnsRo.Height = cy + UiTheme.S(12);
            }
            } // end Page 4

            // ================================================================
            // Page 5: 固件与更新（置顶免责条 + 原厂硬件白名单校验 + 流式布局）
            // ================================================================
            if (onlyPage < 0 || onlyPage == 5)
            {
            int p5Y = 0;
            if (_cardFwNotice != null)
            {
                _cardFwNotice.Left = 0; _cardFwNotice.Top = p5Y; _cardFwNotice.Width = w;
                int cy = _cardFwNotice.ContentTop;
                int btnH = Math.Max(UiTheme.S(34), MeasureTextSize("🔍 原厂硬件白名单校验", Font).Height + UiTheme.S(14));
                int btnW = (_btnVerifyHardware != null) ? Math.Max(UiTheme.S(184), MeasureTextSize(_btnVerifyHardware.Text, _btnVerifyHardware.Font).Width + UiTheme.S(26)) : UiTheme.S(196);
                if (innerFullW >= btnW + UiTheme.S(260))
                {
                    int txtW = innerFullW - btnW - UiTheme.S(16);
                    int th = (_lblFwDisclaimer != null) ? MeasureWrappedHeight(_lblFwDisclaimer.Text, _lblFwDisclaimer.Font, txtW, btnH) : btnH;
                    if (_lblFwDisclaimer != null) _lblFwDisclaimer.SetBounds(pad, cy, txtW, th);
                    if (_btnVerifyHardware != null) _btnVerifyHardware.SetBounds(w - pad - btnW, cy + Math.Max(0, (th - btnH) / 2), btnW, btnH);
                    cy += Math.Max(th, btnH);
                }
                else
                {
                    if (_lblFwDisclaimer != null)
                    {
                        int th = MeasureWrappedHeight(_lblFwDisclaimer.Text, _lblFwDisclaimer.Font, innerFullW, UiTheme.S(44));
                        _lblFwDisclaimer.SetBounds(pad, cy, innerFullW, th);
                        cy += th + UiTheme.S(8);
                    }
                    if (_btnVerifyHardware != null) { _btnVerifyHardware.SetBounds(pad, cy, btnW, btnH); cy += btnH; }
                }
                _cardFwNotice.Height = cy + UiTheme.S(12);
                p5Y = _cardFwNotice.Bottom + gap;
            }
            if (_cardFwCur != null)
            {
                _cardFwCur.Left = 0; _cardFwCur.Top = p5Y; _cardFwCur.Width = w;
                int cy = _cardFwCur.ContentTop;
                int bigH = (_lblFwCurBig != null) ? Math.Max(UiTheme.S(30), MeasureTextSize("v1.13.00", _lblFwCurBig.Font).Height + UiTheme.S(4)) : UiTheme.S(30);
                int dongleW = (_lblFwDongle != null) ? Math.Max(UiTheme.S(160), MeasureTextSize(_lblFwDongle.Text + "  ", _lblFwDongle.Font).Width + UiTheme.S(10)) : UiTheme.S(180);
                if (innerFullW >= dongleW + UiTheme.S(260))
                {
                    if (_lblFwCurBig != null) _lblFwCurBig.SetBounds(pad, cy, innerFullW - dongleW - UiTheme.S(10), bigH);
                    if (_lblFwDongle != null) _lblFwDongle.SetBounds(w - pad - dongleW, cy + Math.Max(0, (bigH - UiTheme.S(24)) / 2), dongleW, UiTheme.S(24));
                    cy += bigH + UiTheme.S(6);
                }
                else
                {
                    if (_lblFwCurBig != null) { _lblFwCurBig.SetBounds(pad, cy, innerFullW, bigH); cy += bigH + UiTheme.S(4); }
                    if (_lblFwDongle != null) { _lblFwDongle.SetBounds(pad, cy, innerFullW, UiTheme.S(22)); cy += UiTheme.S(24); }
                }
                if (_lblFwConnHint != null)
                {
                    int ch = MeasureWrappedHeight(_lblFwConnHint.Text, _lblFwConnHint.Font, innerFullW, UiTheme.S(22));
                    _lblFwConnHint.SetBounds(pad, cy, innerFullW, ch);
                    cy += ch;
                }
                _cardFwCur.Height = cy + UiTheme.S(12);
                p5Y = _cardFwCur.Bottom + gap;
            }
            if (_cardFwUpd != null)
            {
                _cardFwUpd.Left = 0; _cardFwUpd.Top = p5Y; _cardFwUpd.Width = w;
                int cy = _cardFwUpd.ContentTop;
                if (_lblFwUrlTitle != null)
                {
                    int uh = MeasureWrappedHeight(_lblFwUrlTitle.Text, _lblFwUrlTitle.Font, innerFullW, UiTheme.S(20));
                    _lblFwUrlTitle.SetBounds(pad, cy, innerFullW, uh);
                    cy += uh + UiTheme.S(4);
                }
                int btnH = Math.Max(UiTheme.S(30), MeasureTextSize("检查固件更新", Font).Height + UiTheme.S(10));
                int wChk = (_btnCheckUpdate != null) ? Math.Max(UiTheme.S(104), MeasureTextSize(_btnCheckUpdate.Text, _btnCheckUpdate.Font).Width + UiTheme.S(20)) : UiTheme.S(112);
                int wImp = (_btnImportStockFw != null) ? Math.Max(UiTheme.S(162), MeasureTextSize(_btnImportStockFw.Text, _btnImportStockFw.Font).Width + UiTheme.S(22)) : UiTheme.S(176);
                int wOff = (_btnOpenOfficial != null) ? Math.Max(UiTheme.S(98), MeasureTextSize(_btnOpenOfficial.Text, _btnOpenOfficial.Font).Width + UiTheme.S(20)) : UiTheme.S(108);
                int txtH = (_txtManifestUrl != null) ? Math.Max(btnH, _txtManifestUrl.Height) : btnH;
                if (innerFullW >= wChk + wImp + wOff + UiTheme.S(210))
                {
                    int tw = innerFullW - wChk - wImp - wOff - UiTheme.S(24);
                    if (_txtManifestUrl != null) _txtManifestUrl.SetBounds(pad, cy + Math.Max(0, (btnH - _txtManifestUrl.Height) / 2), tw, _txtManifestUrl.Height);
                    if (_btnCheckUpdate != null) _btnCheckUpdate.SetBounds(pad + tw + UiTheme.S(8), cy, wChk, btnH);
                    if (_btnImportStockFw != null) _btnImportStockFw.SetBounds(pad + tw + UiTheme.S(8) + wChk + UiTheme.S(8), cy, wImp, btnH);
                    if (_btnOpenOfficial != null) _btnOpenOfficial.SetBounds(w - pad - wOff, cy, wOff, btnH);
                    cy += Math.Max(btnH, txtH) + UiTheme.S(8);
                }
                else
                {
                    if (_txtManifestUrl != null) { _txtManifestUrl.SetBounds(pad, cy, innerFullW, _txtManifestUrl.Height); cy += _txtManifestUrl.Height + UiTheme.S(6); }
                    if (_btnImportStockFw != null) _btnImportStockFw.SetBounds(pad, cy, Math.Min(innerFullW, wImp), btnH);
                    if (_btnCheckUpdate != null && pad + wImp + UiTheme.S(8) + wChk <= w - pad)
                    {
                        _btnCheckUpdate.SetBounds(pad + wImp + UiTheme.S(8), cy, wChk, btnH);
                        if (_btnOpenOfficial != null && pad + wImp + wChk + UiTheme.S(16) + wOff <= w - pad)
                            _btnOpenOfficial.SetBounds(pad + wImp + wChk + UiTheme.S(16), cy, wOff, btnH);
                        else if (_btnOpenOfficial != null)
                        {
                            cy += btnH + UiTheme.S(6);
                            _btnOpenOfficial.SetBounds(pad, cy, wOff, btnH);
                        }
                    }
                    else
                    {
                        cy += btnH + UiTheme.S(6);
                        if (_btnCheckUpdate != null) _btnCheckUpdate.SetBounds(pad, cy, wChk, btnH);
                        if (_btnOpenOfficial != null) _btnOpenOfficial.SetBounds(pad + wChk + UiTheme.S(8), cy, wOff, btnH);
                    }
                    cy += btnH + UiTheme.S(8);
                }

                if (_lblFwCheckResult != null)
                {
                    int rh = MeasureWrappedHeight(_lblFwCheckResult.Text, _lblFwCheckResult.Font, innerFullW, UiTheme.S(22));
                    _lblFwCheckResult.SetBounds(pad, cy, innerFullW, rh);
                    cy += rh + UiTheme.S(8);
                }

                int relTitleW = (_lblFwRelTitle != null) ? MeasureTextSize(_lblFwRelTitle.Text, _lblFwRelTitle.Font).Width + UiTheme.S(8) : UiTheme.S(104);
                int shaW = (_lblFwSha != null) ? Math.Max(UiTheme.S(136), MeasureTextSize("✓ SHA-256 校验通过  ", _lblFwSha.Font).Width + UiTheme.S(10)) : UiTheme.S(144);
                int cmbH = (_cmbReleases != null) ? _cmbReleases.Height : UiTheme.S(28);
                if (innerFullW >= relTitleW + shaW + UiTheme.S(200))
                {
                    if (_lblFwRelTitle != null) _lblFwRelTitle.SetBounds(pad, cy + Math.Max(0, (cmbH - _lblFwRelTitle.Height) / 2), relTitleW, _lblFwRelTitle.Height);
                    int cw = innerFullW - relTitleW - shaW - UiTheme.S(16);
                    if (_cmbReleases != null) _cmbReleases.SetBounds(pad + relTitleW + UiTheme.S(6), cy, cw, cmbH);
                    if (_lblFwSha != null) _lblFwSha.SetBounds(w - pad - shaW, cy + Math.Max(0, (cmbH - UiTheme.S(22)) / 2), shaW, UiTheme.S(22));
                    cy += cmbH + UiTheme.S(10);
                }
                else
                {
                    if (_lblFwRelTitle != null) { _lblFwRelTitle.SetBounds(pad, cy, innerFullW, UiTheme.S(20)); cy += UiTheme.S(22); }
                    if (_cmbReleases != null) { _cmbReleases.SetBounds(pad, cy, innerFullW, cmbH); cy += cmbH + UiTheme.S(4); }
                    if (_lblFwSha != null) { _lblFwSha.SetBounds(pad, cy, innerFullW, UiTheme.S(20)); cy += UiTheme.S(24); }
                }

                int logH = UiTheme.S(166);
                if (_txtChangelog != null) { _txtChangelog.SetBounds(pad, cy, innerFullW, logH); cy += logH + UiTheme.S(12); }

                Button[] fwBtns = new[] { _btnDoUpdate, _btnDoRollback, _btnClearPersist, _btnCleanTemp };
                int fwBtnH = Math.Max(UiTheme.S(38), MeasureTextSize("撤销更新 · 回滚原厂", Font).Height + UiTheme.S(16));
                int fwBtnGap = UiTheme.S(10);
                bool twoByTwo = (innerFullW < UiTheme.S(640));
                if (!twoByTwo)
                {
                    int fwBtnW = (innerFullW - fwBtnGap * 3) / 4;
                    for (int bi = 0; bi < fwBtns.Length; bi++)
                    {
                        if (fwBtns[bi] == null) continue;
                        int bx = pad + bi * (fwBtnW + fwBtnGap);
                        int bw = (bi == fwBtns.Length - 1) ? (w - pad - bx) : fwBtnW;
                        fwBtns[bi].SetBounds(bx, cy, bw, fwBtnH);
                    }
                    cy += fwBtnH + UiTheme.S(10);
                }
                else
                {
                    int fwBtnW = (innerFullW - fwBtnGap) / 2;
                    for (int bi = 0; bi < fwBtns.Length; bi++)
                    {
                        if (fwBtns[bi] == null) continue;
                        fwBtns[bi].SetBounds(pad + (bi % 2) * (fwBtnW + fwBtnGap), cy + (bi / 2) * (fwBtnH + fwBtnGap), fwBtnW, fwBtnH);
                    }
                    cy += fwBtnH * 2 + fwBtnGap + UiTheme.S(10);
                }

                if (_btnReturnPrevStable != null && _btnReturnPrevStable.Visible)
                {
                    _btnReturnPrevStable.SetBounds(pad, cy, innerFullW, fwBtnH);
                    cy += fwBtnH + UiTheme.S(8);
                }
                if (_lblFwFlashWarn != null)
                {
                    int wh = MeasureWrappedHeight(_lblFwFlashWarn.Text, _lblFwFlashWarn.Font, innerFullW, UiTheme.S(24));
                    _lblFwFlashWarn.SetBounds(pad, cy, innerFullW, wh);
                    cy += wh;
                }
                _cardFwUpd.Height = cy + UiTheme.S(12);
            }
            } // end Page 5

            // ================================================================
            // Page 6: 独立「设置」页（外观 + 右下角托盘/开机自启 + 动画/系统重置，全流式）
            // ================================================================
            if (onlyPage < 0 || onlyPage == 6)
            {
            int p6Y = 0;
            if (_cardAppTheme != null)
            {
                _cardAppTheme.Left = 0; _cardAppTheme.Top = p6Y; _cardAppTheme.Width = w;
                int cy = _cardAppTheme.ContentTop;
                int tglW = UiTheme.S(46), tglH = UiTheme.S(24);
                int btnH = Math.Max(UiTheme.S(28), MeasureTextSize("自定义取色...", Font).Height + UiTheme.S(10));
                int ccW = (_btnCustomColor != null) ? Math.Max(UiTheme.S(118), MeasureTextSize(_btnCustomColor.Text, _btnCustomColor.Font).Width + UiTheme.S(22)) : UiTheme.S(124);
                if (_tglAutoAccent != null) _tglAutoAccent.SetBounds(pad, cy + Math.Max(0, (btnH - tglH) / 2), tglW, tglH);
                if (_lblAutoAccentTitle != null) _lblAutoAccentTitle.Location = new Point(pad + tglW + UiTheme.S(10), cy + Math.Max(0, (btnH - _lblAutoAccentTitle.Height) / 2));
                if (_btnCustomColor != null) _btnCustomColor.SetBounds(w - pad - ccW, cy, ccW, btnH);
                cy += btnH + UiTheme.S(10);

                int swCols = (innerFullW < UiTheme.S(480)) ? 2 : 4;
                int swGap = UiTheme.S(10);
                int swW = (innerFullW - swGap * (swCols - 1)) / swCols;
                int swH = UiTheme.S(40);
                for (int i = 0; i < 8; i++)
                    if (_themeSwatches[i] != null)
                        _themeSwatches[i].SetBounds(pad + (i % swCols) * (swW + swGap), cy + (i / swCols) * (swH + UiTheme.S(8)), swW, swH);
                int swRows = (8 + swCols - 1) / swCols;
                _cardAppTheme.Height = cy + swRows * swH + (swRows - 1) * UiTheme.S(8) + UiTheme.S(12);
                p6Y = _cardAppTheme.Bottom + gap;
            }

            bool setSingleCol = (w < UiTheme.S(780));
            int setHalfW = setSingleCol ? w : (w - gap) / 2;
            int bgH = 0, alH = 0;

            if (_cardAppBg != null)
            {
                _cardAppBg.Left = 0; _cardAppBg.Top = p6Y; _cardAppBg.Width = setHalfW;
                int innerW = Math.Max(UiTheme.S(180), setHalfW - pad * 2);
                int cy = _cardAppBg.ContentTop;
                int btnH = Math.Max(UiTheme.S(30), MeasureTextSize("选择壁纸图片", Font).Height + UiTheme.S(10));
                int w1 = (_btnPickBg != null) ? Math.Max(UiTheme.S(104), MeasureTextSize(_btnPickBg.Text, _btnPickBg.Font).Width + UiTheme.S(18)) : UiTheme.S(124);
                int w2 = (_btnClearBg != null) ? Math.Max(UiTheme.S(68), MeasureTextSize(_btnClearBg.Text, _btnClearBg.Font).Width + UiTheme.S(18)) : UiTheme.S(86);
                int w3 = (_btnResetBgTransform != null) ? Math.Max(UiTheme.S(96), MeasureTextSize(_btnResetBgTransform.Text, _btnResetBgTransform.Font).Width + UiTheme.S(18)) : UiTheme.S(116);
                int bx = pad;
                if (_btnPickBg != null) { _btnPickBg.SetBounds(bx, cy, w1, btnH); bx = _btnPickBg.Right + UiTheme.S(8); }
                if (_btnClearBg != null) { _btnClearBg.SetBounds(bx, cy, w2, btnH); bx = _btnClearBg.Right + UiTheme.S(8); }
                if (_btnResetBgTransform != null)
                {
                    if (bx + w3 > setHalfW - pad) { cy += btnH + UiTheme.S(6); bx = pad; }
                    _btnResetBgTransform.SetBounds(bx, cy, w3, btnH);
                }
                cy += btnH + UiTheme.S(8);
                if (_lblAppBgPath != null)
                {
                    int ph = Math.Max(UiTheme.S(18), MeasureTextSize("Bg", _lblAppBgPath.Font).Height + UiTheme.S(2));
                    _lblAppBgPath.SetBounds(pad, cy, innerW, ph);
                    cy += ph + UiTheme.S(8);
                }
                if (_lblAppFitTitle != null)
                {
                    _lblAppFitTitle.Location = new Point(pad, cy);
                    cy += Math.Max(UiTheme.S(18), _lblAppFitTitle.Height) + UiTheme.S(4);
                }
                int fGap = UiTheme.S(6);
                int fBtnW = Math.Max(UiTheme.S(64), (innerW - fGap * 2) / 3);
                for (int i = 0; i < 3; i++)
                    if (_fitModeBtns[i] != null) _fitModeBtns[i].SetBounds(pad + i * (fBtnW + fGap), cy, fBtnW, btnH);
                cy += btnH + UiTheme.S(12);

                int sldH = SmoothSlider.RecommendedHeight(true);
                int lblH = Math.Max(UiTheme.S(18), MeasureTextSize("图像缩放比例", Font).Height + UiTheme.S(2));
                if (_lblAppZoomTitle != null) _lblAppZoomTitle.Location = new Point(pad, cy);
                if (_lblAppZoomVal != null) _lblAppZoomVal.SetBounds(setHalfW - pad - UiTheme.S(90), cy, UiTheme.S(90), lblH);
                cy += lblH + UiTheme.S(2);
                if (_sldAppZoom != null) { _sldAppZoom.SetBounds(pad, cy, innerW, sldH); cy += sldH + UiTheme.S(10); }

                int subHalf = Math.Max(UiTheme.S(80), (innerW - UiTheme.S(14)) / 2);
                int rxOff = pad + subHalf + UiTheme.S(14);
                if (_lblAppOffXTitle != null) _lblAppOffXTitle.Location = new Point(pad, cy);
                if (_lblAppOffXVal != null) _lblAppOffXVal.SetBounds(pad + subHalf - UiTheme.S(64), cy, UiTheme.S(64), lblH);
                if (_lblAppOffYTitle != null) _lblAppOffYTitle.Location = new Point(rxOff, cy);
                if (_lblAppOffYVal != null) _lblAppOffYVal.SetBounds(rxOff + subHalf - UiTheme.S(64), cy, UiTheme.S(64), lblH);
                cy += lblH + UiTheme.S(2);
                if (_sldAppOffX != null) _sldAppOffX.SetBounds(pad, cy, subHalf, sldH);
                if (_sldAppOffY != null) _sldAppOffY.SetBounds(rxOff, cy, subHalf, sldH);
                cy += sldH;
                bgH = cy + UiTheme.S(12);
                _cardAppBg.Height = bgH;
            }

            if (_cardAppAlpha != null)
            {
                int ax = setSingleCol ? 0 : (setHalfW + gap);
                int ay = setSingleCol && _cardAppBg != null ? (_cardAppBg.Bottom + gap) : p6Y;
                int aw = setSingleCol ? w : (w - ax);
                _cardAppAlpha.Left = ax; _cardAppAlpha.Top = ay; _cardAppAlpha.Width = aw;
                int innerW = Math.Max(UiTheme.S(180), aw - pad * 2);
                int cy = _cardAppAlpha.ContentTop;
                int sldH = Math.Max(UiTheme.S(22), SmoothSlider.RecommendedHeight(true) - UiTheme.S(4));
                int lblH = Math.Max(UiTheme.S(18), MeasureTextSize("透明度", Font).Height + UiTheme.S(2));
                Action<Label, Label, SmoothSlider> placeAlpha = (lt, lv, sl) => {
                    if (lt != null) lt.Location = new Point(pad, cy);
                    if (lv != null) lv.SetBounds(aw - pad - UiTheme.S(80), cy, UiTheme.S(80), lblH);
                    cy += lblH + UiTheme.S(2);
                    if (sl != null) { sl.SetBounds(pad, cy, innerW, sldH); cy += sldH + UiTheme.S(6); }
                };
                placeAlpha(_lblAppDimTitle, _lblAppDimVal, _sldAppDim);
                placeAlpha(_lblAppCardTitle, _lblAppCardVal, _sldAppCard);
                placeAlpha(_lblAppBorderAlphaTitle, _lblAppBorderAlphaVal, _sldAppBorderAlpha);
                placeAlpha(_lblAppCtlAlphaTitle, _lblAppCtlAlphaVal, _sldAppCtlAlpha);
                placeAlpha(_lblAppBorderTitle, _lblAppBorderVal, _sldAppBorder);
                alH = cy + UiTheme.S(8);
                _cardAppAlpha.Height = alH;
            }

            if (!setSingleCol && _cardAppBg != null && _cardAppAlpha != null)
            {
                int unifiedH = Math.Max(bgH, alH);
                _cardAppBg.Height = unifiedH;
                _cardAppAlpha.Height = unifiedH;
            }

            int trayTop = Math.Max(_cardAppBg != null ? _cardAppBg.Bottom : p6Y, _cardAppAlpha != null ? _cardAppAlpha.Bottom : p6Y) + gap;
            if (_cardAppTray != null)
            {
                _cardAppTray.Left = 0; _cardAppTray.Top = trayTop; _cardAppTray.Width = w;
                int cy = _cardAppTray.ContentTop;
                int tglW = UiTheme.S(46), tglH = UiTheme.S(24);
                int btnH = Math.Max(UiTheme.S(28), MeasureTextSize("立即收进托盘", Font).Height + UiTheme.S(10));
                int trayNowW = (_btnTrayNow != null) ? Math.Max(UiTheme.S(112), MeasureTextSize(_btnTrayNow.Text, _btnTrayNow.Font).Width + UiTheme.S(22)) : UiTheme.S(120);

                // 第 1 行：最小化/关闭收进托盘 + 立即收进托盘按钮
                if (_tglMinToTray != null) _tglMinToTray.SetBounds(pad, cy + Math.Max(0, (btnH - tglH) / 2), tglW, tglH);
                int row1TxtW = Math.Max(UiTheme.S(160), w - pad * 2 - tglW - UiTheme.S(10) - trayNowW - UiTheme.S(10));
                int row1H = (_lblMinToTrayTitle != null) ? MeasureWrappedHeight(_lblMinToTrayTitle.Text, _lblMinToTrayTitle.Font, row1TxtW, btnH) : btnH;
                if (_lblMinToTrayTitle != null) _lblMinToTrayTitle.SetBounds(pad + tglW + UiTheme.S(10), cy, row1TxtW, row1H);
                if (_btnTrayNow != null) _btnTrayNow.SetBounds(w - pad - trayNowW, cy + Math.Max(0, (row1H - btnH) / 2), trayNowW, btnH);
                cy += Math.Max(btnH, row1H) + UiTheme.S(10);

                // 第 2 行：Windows 开机自启
                if (_tglStartWithWin != null) _tglStartWithWin.SetBounds(pad, cy + Math.Max(0, (tglH - tglH) / 2), tglW, tglH);
                int fullRowTxtW = Math.Max(UiTheme.S(180), w - pad * 2 - tglW - UiTheme.S(10));
                int row2H = (_lblStartWithWinTitle != null) ? MeasureWrappedHeight(_lblStartWithWinTitle.Text, _lblStartWithWinTitle.Font, fullRowTxtW, tglH) : tglH;
                if (_lblStartWithWinTitle != null) _lblStartWithWinTitle.SetBounds(pad + tglW + UiTheme.S(10), cy, fullRowTxtW, row2H);
                cy += Math.Max(tglH, row2H) + UiTheme.S(10);

                // 第 3 行：开机自启静默收进托盘
                if (_tglStartInTray != null) _tglStartInTray.SetBounds(pad, cy, tglW, tglH);
                int row3H = (_lblStartInTrayTitle != null) ? MeasureWrappedHeight(_lblStartInTrayTitle.Text, _lblStartInTrayTitle.Font, fullRowTxtW, tglH) : tglH;
                if (_lblStartInTrayTitle != null) _lblStartInTrayTitle.SetBounds(pad + tglW + UiTheme.S(10), cy, fullRowTxtW, row3H);
                cy += Math.Max(tglH, row3H) + UiTheme.S(8);

                if (_lblTrayHint != null)
                {
                    int hh = MeasureWrappedHeight(_lblTrayHint.Text, _lblTrayHint.Font, innerFullW, UiTheme.S(18));
                    _lblTrayHint.SetBounds(pad, cy, innerFullW, hh);
                    cy += hh;
                }
                _cardAppTray.Height = cy + UiTheme.S(12);
                trayTop = _cardAppTray.Bottom + gap;
            }

            if (_cardAppSys != null)
            {
                _cardAppSys.Left = 0; _cardAppSys.Top = trayTop; _cardAppSys.Width = w;
                int cy = _cardAppSys.ContentTop;
                int tglW = UiTheme.S(46), tglH = UiTheme.S(24);
                int btnH = Math.Max(UiTheme.S(28), MeasureTextSize("一键强行关闭加速", Font).Height + UiTheme.S(10));
                int forceW = (_btnForceOffEppSys != null) ? Math.Max(UiTheme.S(116), MeasureTextSize(_btnForceOffEppSys.Text, _btnForceOffEppSys.Font).Width + UiTheme.S(22)) : UiTheme.S(128);
                if (_tglWinEppSys != null) _tglWinEppSys.SetBounds(w - pad - tglW, cy + Math.Max(0, (btnH - tglH) / 2), tglW, tglH);
                if (_btnForceOffEppSys != null) _btnForceOffEppSys.SetBounds(w - pad - tglW - UiTheme.S(10) - forceW, cy, forceW, btnH);
                int txtW = Math.Max(UiTheme.S(160), (_btnForceOffEppSys != null && _btnForceOffEppSys.Visible ? _btnForceOffEppSys.Left : (w - pad - tglW)) - pad - UiTheme.S(10));
                int txtH = (_lblWinEppSys != null) ? MeasureWrappedHeight(_lblWinEppSys.Text, _lblWinEppSys.Font, txtW, btnH) : btnH;
                if (_lblWinEppSys != null) _lblWinEppSys.SetBounds(pad, cy, txtW, txtH);
                cy += Math.Max(btnH, txtH) + UiTheme.S(10);

                // 界面丝滑动画开关行
                if (_tglUiAnim != null) _tglUiAnim.SetBounds(pad, cy + Math.Max(0, (btnH - tglH) / 2), tglW, tglH);
                int animTxtW = Math.Max(UiTheme.S(180), w - pad * 2 - tglW - UiTheme.S(10));
                int animTxtH = (_lblUiAnimTitle != null) ? MeasureWrappedHeight(_lblUiAnimTitle.Text, _lblUiAnimTitle.Font, animTxtW, btnH) : btnH;
                if (_lblUiAnimTitle != null) _lblUiAnimTitle.SetBounds(pad + tglW + UiTheme.S(10), cy, animTxtW, animTxtH);
                cy += Math.Max(btnH, animTxtH) + UiTheme.S(10);

                // 新机原厂硬件验证记录行
                int rvW = (_btnResetVerifiedDevs != null) ? Math.Max(UiTheme.S(142), MeasureTextSize(_btnResetVerifiedDevs.Text, _btnResetVerifiedDevs.Font).Width + UiTheme.S(22)) : UiTheme.S(156);
                if (innerFullW >= rvW + UiTheme.S(240))
                {
                    int vw = innerFullW - rvW - UiTheme.S(10);
                    int vh = (_lblVerifiedDevInfo != null) ? MeasureWrappedHeight(_lblVerifiedDevInfo.Text, _lblVerifiedDevInfo.Font, vw, btnH) : btnH;
                    if (_lblVerifiedDevInfo != null) _lblVerifiedDevInfo.SetBounds(pad, cy, vw, vh);
                    if (_btnResetVerifiedDevs != null) _btnResetVerifiedDevs.SetBounds(w - pad - rvW, cy + Math.Max(0, (vh - btnH) / 2), rvW, btnH);
                    cy += Math.Max(btnH, vh) + UiTheme.S(10);
                }
                else
                {
                    if (_lblVerifiedDevInfo != null)
                    {
                        int vh = MeasureWrappedHeight(_lblVerifiedDevInfo.Text, _lblVerifiedDevInfo.Font, innerFullW, UiTheme.S(22));
                        _lblVerifiedDevInfo.SetBounds(pad, cy, innerFullW, vh);
                        cy += vh + UiTheme.S(6);
                    }
                    if (_btnResetVerifiedDevs != null) { _btnResetVerifiedDevs.SetBounds(pad, cy, rvW, btnH); cy += btnH + UiTheme.S(10); }
                }

                int rw1 = (_btnResetWin != null) ? Math.Max(UiTheme.S(172), MeasureTextSize(_btnResetWin.Text, _btnResetWin.Font).Width + UiTheme.S(24)) : UiTheme.S(196);
                int rw2 = (_btnResetVisual != null) ? Math.Max(UiTheme.S(180), MeasureTextSize(_btnResetVisual.Text, _btnResetVisual.Font).Width + UiTheme.S(24)) : UiTheme.S(204);
                if (_btnResetWin != null) _btnResetWin.SetBounds(pad, cy, rw1, btnH);
                if (_btnResetVisual != null)
                {
                    if (pad + rw1 + UiTheme.S(10) + rw2 <= w - pad)
                        _btnResetVisual.SetBounds(pad + rw1 + UiTheme.S(10), cy, rw2, btnH);
                    else
                    {
                        cy += btnH + UiTheme.S(8);
                        _btnResetVisual.SetBounds(pad, cy, rw2, btnH);
                    }
                }
                cy += btnH;
                _cardAppSys.Height = cy + UiTheme.S(12);
            }
            } // end Page 6
        }

        void ApplyExpertModeVisibility()
        {
            if (_pnlExpertFpsBlock != null) _pnlExpertFpsBlock.Visible = false;
            if (_cardFrameSync != null) _cardFrameSync.Visible = true;
            if (_btnToggleDev != null) _btnToggleDev.Visible = true;
            DoResponsiveRelayout();
        }

        // ====================================================================
        // Page 0 · 性能总览（双栏 Bento 布局，一屏直达核心高频设置）
        // ====================================================================
        void BuildPagePerformance(Panel p)
        {
            p.AutoScroll = true;

            // --- 左栏 Card 1：频率与响应中枢 ---
            _cardFreqHub = new CardPanel
            {
                Location = new Point(0, 0),
                Size = new Size(LEFT_COL_W, 156),
                CardTitle = L("频率与响应中枢", "Frequency & Response Hub"),
                CardSubtitle = ""
            };
            _lblFpsCompare = new Label
            {
                Location = new Point(LEFT_COL_W - 290, 12),
                Size = new Size(274, 20),
                ForeColor = UiTheme.Cyan,
                Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                Text = ""
            };
            _cardFreqHub.Controls.Add(_lblFpsCompare);

            // 第 1 行：USB 回报率（Hz）— 只管鼠标每秒向电脑发多少次
            _lblUsbRateTitle = new Label
            {
                Text = L("回报率", "Polling Rate"),
                Location = new Point(16, 54),
                Size = new Size(80, 20),
                ForeColor = UiTheme.Muted,
                Font = new Font("Microsoft YaHei UI", 8.3f, FontStyle.Bold)
            };
            _cardFreqHub.Controls.Add(_lblUsbRateTitle);
            _ratePillBar = new FluidPillBar { Location = new Point(100, 48), Size = new Size(354, 36) };
            _ratePillBar.AttachToolTip(_tips);
            _ratePillBar.SetItems(new[] { "1000 Hz", "2000 Hz", "4000 Hz", "8000 Hz" });
            _ratePillBar.ItemClicked += (idx) => { if (idx >= 0 && idx < 4) OnUsbRatePicked(_rateVals[idx]); };
            _cardFreqHub.Controls.Add(_ratePillBar);

            // 第 2 行：传感器刷新率（FPS）— 直接选具体数值：1K / 2K / 4K / 8K / 16K（同档写 fpsOverride=0）
            _lblSensorFpsTitle = new Label
            {
                Text = L("传感器刷新率", "Sensor Refresh"),
                Location = new Point(16, 96),
                Size = new Size(80, 20),
                ForeColor = UiTheme.Muted,
                Font = new Font("Microsoft YaHei UI", 8.3f, FontStyle.Bold)
            };
            _cardFreqHub.Controls.Add(_lblSensorFpsTitle);
            _scanPillBar = new FluidPillBar { Location = new Point(100, 90), Size = new Size(354, 36) };
            _scanPillBar.AttachToolTip(_tips);
            _scanPillBar.SetItems(new[] { "1K", "2K", "4K", "8K", "16K" });
            _scanPillBar.ItemClicked += (idx) => { if (idx >= 0 && idx < _scanVals.Length) OnScanHzPicked(_scanVals[idx]); };
            _cardFreqHub.Controls.Add(_scanPillBar);

            _lblFpsHint = new Label
            {
                Location = new Point(16, 132),
                Size = new Size(LEFT_COL_W - 32, 20),
                ForeColor = UiTheme.Dim,
                Font = new Font("Microsoft YaHei UI", 8.0f),
                Text = ""
            };
            _cardFreqHub.Controls.Add(_lblFpsHint);

            _pnlExpertFpsBlock = new Panel { Visible = false, Size = new Size(1, 1) };
            for (int pos = 0; pos <= 4; pos++) _fpsBtns[pos] = null;
            _cardFreqHub.Controls.Add(_pnlExpertFpsBlock);
            p.Controls.Add(_cardFreqHub);

            // --- 左栏 Card 2：硬件帧同步开关（五档通用，v1.13.00+ 全五档自由开关） ---
            _cardFrameSync = new CardPanel
            {
                Location = new Point(0, 140),
                Size = new Size(LEFT_COL_W, 108),
                CardTitle = L("硬件帧同步 (Frame Sync)", "Hardware Frame Sync"),
                CardSubtitle = ""
            };
            _lblSensorMode = new Label
            {
                Location = new Point(220, 12),
                Size = new Size(LEFT_COL_W - 236, 20),
                Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold),
                ForeColor = UiTheme.Accent,
                TextAlign = ContentAlignment.MiddleRight,
                Text = ""
            };
            _cardFrameSync.Controls.Add(_lblSensorMode);

            _lblFsLeftTitle = new Label
            {
                Text = L("帧同步（开 = 锁相稳定 · 关 = 异步直出）", "Frame Sync (ON = Locked · OFF = Async)"),
                Location = new Point(16, 46),
                Size = new Size(LEFT_COL_W - 96, 22),
                AutoEllipsis = true,
                ForeColor = UiTheme.Text,
                Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold)
            };
            _cardFrameSync.Controls.Add(_lblFsLeftTitle);
            _lblFsPersist = new Label
            {
                Text = "",
                Location = new Point(16, 72),
                Size = new Size(LEFT_COL_W - 32, 36),
                ForeColor = UiTheme.Muted,
                Font = new Font("Microsoft YaHei UI", 7.8f)
            };
            _tglFrameSync = new ToggleSwitch { Location = new Point(LEFT_COL_W - 64, 44), OnColor = UiTheme.Accent, Enabled = false, TabStop = true };
            _tglFrameSync.CheckedChanged += (s, e) => { if (!_loadingUi) OnFrameSyncOr16KToggled(); };

            // 兼容保留旧字段（已并入五档回报率的 16K 档，界面隐藏避免重复入口打架）
            _fsSepLine = new Panel { Visible = false };
            _lblFsRightTitle = new Label { Visible = false };
            _lbl16kPersist = new Label { Visible = false };
            _tglOc16k = new ToggleSwitch { Visible = false, Enabled = false, TabStop = false };
            _cardFrameSync.Controls.AddRange(new Control[] { _lblFsPersist, _tglFrameSync, _fsSepLine, _lblFsRightTitle, _lbl16kPersist, _tglOc16k });
            p.Controls.Add(_cardFrameSync);

            // --- 左栏 Card 3：4 档一键手感组合预设（2×2 宽敞卡片网格） ---
            _cardPresetHub = new CardPanel
            {
                Location = new Point(0, 292),
                Size = new Size(LEFT_COL_W, 218),
                CardTitle = L("一键手感组合预设", "One-Click Feel Presets"),
                CardSubtitle = L("仅组合死区与落地平滑 · 写入板载 Flash 断电保留", "Combines Deadzone & Landing · Flash persistent")
            };
            string[] pTitles = {
                L("① V4P 原厂柔稳", "① V4P Stock Soft"),
                L("② V3P 经典均衡", "② V3P Balanced"),
                L("③ 零死区微平滑", "③ Zero-DZ Crisp"),
                L("④ 零阻尼极限裸感", "④ Zero-Damp Raw")
            };
            string[] pBadges = { L("默认", "Stock"), L("推荐", "Best"), L("进阶", "Crisp"), L("极限", "Raw") };
            string[] pSubs = {
                L("死区 40 + 平滑 32 (原厂默认)\n官方出厂柔稳阻尼 · 基准对比", "DZ 40 + Smooth 32 (Factory Stock)\nFactory soft feel · Baseline"),
                L("死区 32 + 平滑 2 (关 CPI 降档)\nV3P 干脆落地 · 稳准跟手首选", "DZ 32 + Smooth 2 (Downshift OFF)\nV3P crisp landing · Balanced aim"),
                L("死区 0 + 平滑 2 (关 CPI 降档)\n零起手门槛 · 极微抬放防抖", "DZ 0 + Smooth 2 (Downshift OFF)\nInstant start · Micro landing guard"),
                L("死区 0 + 平滑 0 (阻尼全关)\n100% 原始传感器裸感", "DZ 0 + Smooth 0 (All filters OFF)\n100% raw sensor output")
            };
            Color[] pCols = {
                UiTheme.Muted,
                UiTheme.Accent,
                UiTheme.Cyan,
                UiTheme.Warn
            };
            int pCardW = (LEFT_COL_W - 32 - 12) / 2;
            int pCardH = 74;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                int col = i % 2;
                int row = i / 2;
                var card = new QuickPresetCard
                {
                    Location = new Point(16 + col * (pCardW + 12), 50 + row * (pCardH + 10)),
                    Size = new Size(pCardW, pCardH),
                    TitleText = pTitles[i],
                    BadgeText = pBadges[i],
                    ActiveTagText = L("生效中", "ACTIVE"),
                    SubText = pSubs[i],
                    Accent = pCols[i],
                    Enabled = false
                };
                card.Click += (s, e) => ApplyQuickPresetClick(idx);
                _presetBtns[i] = card;
                _cardPresetHub.Controls.Add(card);
            }
            p.Controls.Add(_cardPresetHub);

            // --- 右栏 Card 4：板载 DPI 档位（100 - 50,000，1-DPI 精调） ---
            var cDpi = new CardPanel
            {
                Location = new Point(RIGHT_COL_X, 0),
                Size = new Size(RIGHT_COL_W, 272),
                CardTitle = L("板载 DPI 档位", "Onboard DPI Stages"),
                CardSubtitle = L("100 – 50,000 · 支持 1-DPI 步进", "100 – 50,000 · 1-DPI Step")
            };
            _cardDpi = cDpi;
            _chkSplitXY = new CheckBox { Text = L("独立 X/Y", "Split X/Y"), Location = new Point(16, 48), AutoSize = true, ForeColor = UiTheme.Muted };
            _chkSplitXY.CheckedChanged += (s, e) => UpdateDpiSplitUi();
            _chkDpiStep1 = new CheckBox { Text = L("1 步进", "1-Step"), Location = new Point(108, 48), AutoSize = true, ForeColor = UiTheme.Accent, Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold) };
            _chkDpiStep1.CheckedChanged += (s, e) => {
                int inc = _chkDpiStep1.Checked ? 1 : 50;
                for (int k = 0; k < 5; k++)
                {
                    if (_dpiX[k] != null) _dpiX[k].Increment = inc;
                    if (_dpiY[k] != null) _dpiY[k].Increment = inc;
                }
            };
            _btnAddStage = MakeMiniBtn(L("+ 增档", "+ Add"), new Point(RIGHT_COL_W - 166, 44), 72);
            _btnDelStage = MakeMiniBtn(L("- 删档", "- Del"), new Point(RIGHT_COL_W - 88, 44), 72);
            _btnAddStage.Height = 26; _btnDelStage.Height = 26;
            _btnAddStage.Click += (s, e) => { if (_stageCount < 5) { _stageCount++; UpdateDpiRowsVisible(); } };
            _btnDelStage.Click += (s, e) => { if (_stageCount > 1) { _stageCount--; UpdateDpiRowsVisible(); } };
            cDpi.Controls.AddRange(new Control[] { _chkSplitXY, _chkDpiStep1, _btnAddStage, _btnDelStage });

            int[] defDpi = new[] { 400, 800, 1600, 3200, 6400 };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var row = new Panel { Location = new Point(14, 80 + i * 36), Size = new Size(RIGHT_COL_W - 28, 32), BackColor = UiTheme.Bg };
                var rad = new RadioButton { Text = L("档位", "S") + (i + 1), Location = new Point(10, 6), Width = 66, ForeColor = UiTheme.Text, Checked = (i == 0) };
                rad.CheckedChanged += (s, e) => {
                    if (rad.Checked)
                    {
                        for (int j = 0; j < 5; j++) if (j != idx) _dpiRadios[j].Checked = false;
                        UpdateHeroKpi();
                    }
                };
                var lx = new Label { Text = "X:", Location = new Point(84, 7), AutoSize = true, ForeColor = UiTheme.Muted };
                var nx = MakeNum(100, 50000, defDpi[i], 50, new Point(106, 4), 104);
                var ly = new Label { Text = "Y:", Location = new Point(226, 7), AutoSize = true, ForeColor = UiTheme.Muted };
                var ny = MakeNum(100, 50000, defDpi[i], 50, new Point(248, 4), 104);
                nx.ValueChanged += (s, e) => {
                    if (!_loadingUi && !_chkSplitXY.Checked) ny.Value = nx.Value;
                    UpdateHeroKpi();
                    if (!_loadingUi) MarkDirty(true);
                };
                row.Controls.AddRange(new Control[] { rad, lx, nx, ly, ny });
                _dpiRadios[i] = rad; _dpiLblX[i] = lx; _dpiLblY[i] = ly; _dpiX[i] = nx; _dpiY[i] = ny; _dpiRows[i] = row;
                cDpi.Controls.Add(row);
            }
            p.Controls.Add(cDpi);

            // --- 右栏 Card 5：抬起落地高度 LOD ---
            var cLod = new CardPanel
            {
                Location = new Point(RIGHT_COL_X, 286),
                Size = new Size(RIGHT_COL_W, 148),
                CardTitle = L("抬起落地高度 (LOD)", "Lift-Off & Landing (LOD)"),
                CardSubtitle = L("26 级非对称精调", "26-level Asym")
            };
            _cardLod = cLod;
            _radLodSym  = new RadioButton { Text = L("对称 3 档", "Symmetric"), Location = new Point(16, 48), AutoSize = true, ForeColor = UiTheme.Text };
            _radLodAsym = new RadioButton { Text = L("非对称 26 级", "Asymmetric"), Location = new Point(126, 48), AutoSize = true, ForeColor = UiTheme.Text, Checked = true };
            _cmbLodPreset = new DarkComboBox { Location = new Point(16, 86), Width = 240 };
            _cmbLodPreset.Items.AddRange(new object[] { L("低 (约 1 mm · 极低断开)", "Low (~1 mm)"), L("中 (约 2 mm · 均衡)", "Medium (~2 mm)"), L("高 (约 3 mm · 兼容粗垫)", "High (~3 mm)") });
            _cmbLodPreset.SelectedIndex = 1;

            var lLift = new Label { Text = L("抬升断开", "Lift-Off"), Location = new Point(16, 82), Size = new Size(64, 20), ForeColor = UiTheme.Muted };
            _lblLodLiftTitle = lLift;
            _sldLodLift = new SmoothSlider { Location = new Point(82, 76), Size = new Size(206, 30), Minimum = 2, Maximum = 26, Compact = true, Accent = UiTheme.Accent };
            _sldLodLift.SetValueImmediate(11);
            _lblLodLiftVal = new Label { Text = "11", Location = new Point(294, 82), Size = new Size(124, 20), ForeColor = UiTheme.Accent, Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight };

            var lLand = new Label { Text = L("落回恢复", "Landing"), Location = new Point(16, 114), Size = new Size(64, 20), ForeColor = UiTheme.Muted };
            _lblLodLandTitle = lLand;
            _sldLodLand = new SmoothSlider { Location = new Point(82, 108), Size = new Size(206, 30), Minimum = 1, Maximum = 25, Compact = true, Accent = UiTheme.Cyan };
            _sldLodLand.SetValueImmediate(3);
            _lblLodLandVal = new Label { Text = "3", Location = new Point(294, 114), Size = new Size(124, 20), ForeColor = UiTheme.Cyan, Font = new Font("Microsoft YaHei UI", 8.4f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight };

            Action updateLodLabels = () => {
                _lblLodLiftVal.Text = string.Format(L("{0} 级 (≈{1:0.0}mm)", "Lv.{0} (~{1:0.0}mm)"), _sldLodLift.Value, 0.8 + (_sldLodLift.Value - 1) * 0.088);
                _lblLodLandVal.Text = string.Format(L("{0} 级 (≈{1:0.0}mm)", "Lv.{0} (~{1:0.0}mm)"), _sldLodLand.Value, 0.8 + (_sldLodLand.Value - 1) * 0.088);
                UpdateHeroKpi();
            };
            _sldLodLift.ValueChanged += (s, e) => { if (_sldLodLand.Value >= _sldLodLift.Value) _sldLodLand.Value = _sldLodLift.Value - 1; updateLodLabels(); if (!_loadingUi) MarkDirty(true); };
            _sldLodLand.ValueChanged += (s, e) => { if (_sldLodLand.Value >= _sldLodLift.Value) _sldLodLift.Value = Math.Min(26, _sldLodLand.Value + 1); updateLodLabels(); if (!_loadingUi) MarkDirty(true); };
            updateLodLabels();

            Action syncLodVis = () => {
                bool a = _radLodAsym.Checked;
                _cmbLodPreset.Visible = !a;
                lLift.Visible = _sldLodLift.Visible = _lblLodLiftVal.Visible = lLand.Visible = _sldLodLand.Visible = _lblLodLandVal.Visible = a;
            };
            _radLodSym.CheckedChanged += (s, e) => syncLodVis();
            _radLodAsym.CheckedChanged += (s, e) => syncLodVis();
            syncLodVis();
            cLod.Controls.AddRange(new Control[] { _radLodSym, _radLodAsym, _cmbLodPreset, lLift, _sldLodLift, _lblLodLiftVal, lLand, _sldLodLand, _lblLodLandVal });
            p.Controls.Add(cLod);

            // --- 右栏 Card 6：休眠与低电量 ---
            var cPwr = new CardPanel
            {
                Location = new Point(RIGHT_COL_X, 448),
                Size = new Size(RIGHT_COL_W, 84),
                CardTitle = L("休眠与低电量", "Power Management"),
                CardSubtitle = L("板载省电策略", "Onboard")
            };
            _cardPwr = cPwr;
            _lblSleepTitle = new Label { Text = L("休眠(秒):", "Sleep(s):"), Location = new Point(16, 51), AutoSize = true, ForeColor = UiTheme.Muted };
            _numSleep = MakeNum(0, 65535, 300, 60, new Point(84, 48), 96);
            _lblLowBatTitle = new Label { Text = L("低电(%):", "LowBat(%):"), Location = new Point(214, 51), AutoSize = true, ForeColor = UiTheme.Muted };
            _numLowBat = MakeNum(5, 100, 30, 5, new Point(292, 48), 96);
            cPwr.Controls.AddRange(new Control[] { _lblSleepTitle, _numSleep, _lblLowBatTitle, _numLowBat });
            p.Controls.Add(cPwr);

            // --- 右栏 Card 7：Windows 系统「提高指针精确度（鼠标加速）」强关警示 ---
            _cardWinEpp = new CardPanel
            {
                Location = new Point(RIGHT_COL_X, 544),
                Size = new Size(RIGHT_COL_W, 88),
                CardTitle = L("Windows 提高指针精确度", "Windows Pointer Precision"),
                CardSubtitle = L("建议强行关闭 · 1:1 原始定位", "Strongly recommend OFF")
            };
            _lblWinEppPerf = new Label
            {
                Location = new Point(16, 48),
                Size = new Size(RIGHT_COL_W - 176, 32),
                Font = new Font("Microsoft YaHei UI", 8.2f, FontStyle.Bold),
                ForeColor = UiTheme.Muted,
                Text = ""
            };
            _btnForceOffEppPerf = MakeMiniBtn(L("强行关闭", "Force OFF"), new Point(RIGHT_COL_W - 154, 48), 86);
            _btnForceOffEppPerf.Height = 28;
            _btnForceOffEppPerf.BackColor = UiTheme.ErrSoft;
            _btnForceOffEppPerf.ForeColor = UiTheme.Err;
            _btnForceOffEppPerf.FlatAppearance.BorderColor = UiTheme.Err;
            _btnForceOffEppPerf.Click += (s, e) => SetWindowsPointerPrecision(false);

            _tglWinEppPerf = new ToggleSwitch { Location = new Point(RIGHT_COL_W - 60, 51), OnColor = UiTheme.Err };
            _tglWinEppPerf.CheckedChanged += (s, e) => { if (!_loadingUi) SetWindowsPointerPrecision(_tglWinEppPerf.Checked); };
            _cardWinEpp.Controls.AddRange(new Control[] { _lblWinEppPerf, _btnForceOffEppPerf, _tglWinEppPerf });
            p.Controls.Add(_cardWinEpp);
        }

        // ====================================================================
        // Page 1 · 传感器精调（完整保留带 V3P/V4P 预设刻度锚点的 SmoothSlider 滑轨！）
        // ====================================================================
        void BuildPageSensor(Panel p)
        {
            p.AutoScroll = true;

            // Card 1：手感精细调校（全宽 1040px，预设滑轨超级舒展，绝不拥挤！）
            var cAdv = new CardPanel
            {
                Location = new Point(0, 0),
                Size = new Size(CARD_W, 276),
                CardTitle = L("手感精细调校（带 V3P / V4P 预设刻度 · 板载掉电持久化）", "Fine Feel Tuning (V3P / V4P Preset Markers · Flash Persistent)"),
                CardSubtitle = L("点击下方预设刻度文字可直接吸附，改完点右下角「应用」存入鼠标", "Click any preset marker below to snap · Click Apply to save to Flash")
            };
            _cardFeelAdv = cAdv;

            _lblHookNotice = new Label
            {
                Location = new Point(16, 48),
                Size = new Size(CARD_W - 380, 20),
                ForeColor = UiTheme.Warn,
                UseMnemonic = false,
                Font = new Font("Microsoft YaHei UI", 8.4f),
                Text = ""
            };
            _btnToggleDev = MakeMiniBtn(L("高级 / 寄存器 ▾", "Dev Regs ▾"), new Point(CARD_W - 348, 44), 132);
            _btnToggleDev.Height = 28;
            _btnToggleDev.ForeColor = UiTheme.Muted;
            _btnToggleDev.Click += (s, e) => {
                _showDevRegs = !_showDevRegs;
                if (_cardTel != null) _cardTel.Visible = _showDevRegs;
                if (_cardDbg != null) _cardDbg.Visible = _showDevRegs;
                _btnToggleDev.Text = _showDevRegs ? L("收起寄存器 ▴", "Hide Regs ▴") : L("高级 / 寄存器 ▾", "Dev Regs ▾");
                DoResponsiveRelayout();
            };

            _btnRestoreSensor = MakeMiniBtn(L("一键恢复 V4P 原厂基线", "Restore V4P Baseline"), new Point(CARD_W - 206, 44), 190);
            _btnRestoreSensor.Height = 28;
            _btnRestoreSensor.BackColor = UiTheme.WarnSoft;
            _btnRestoreSensor.ForeColor = UiTheme.Warn;
            _btnRestoreSensor.FlatAppearance.BorderColor = UiTheme.Warn;
            _btnRestoreSensor.Click += (s, e) => RestoreSensorBaseline();

            // 静止死区滑轨 (0 - 63) — 完整保留全部预设刻度锚点
            _lblDzTitle = new Label { Text = L("静止死区", "Rest Deadzone"), Location = new Point(16, 80), ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold) };
            _lblDzDesc = new Label { Text = L("越小越灵敏（微动即响应）；越大越能过滤手抖与鼠标垫底噪", "Lower = instant micro-aim; higher = filters jitter & pad noise"), Location = new Point(96, 82), ForeColor = UiTheme.Muted, Font = new Font("Microsoft YaHei UI", 8.1f) };
            cAdv.Controls.AddRange(new Control[] { _lblDzTitle, _lblDzDesc });
            _lblDzVal = new Label { Text = "", Location = new Point(CARD_W - 270, 80), Size = new Size(254, 20), ForeColor = UiTheme.Accent, Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight };
            _sldDeadzone = new SmoothSlider
            {
                Location = new Point(16, 102),
                Size = new Size(CARD_W - 32, 48),
                Minimum = 0,
                Maximum = 63,
                Accent = UiTheme.Accent,
                FormatBubble = (v) => DescribeDeadzone(v, _zh)
            };
            _sldDeadzone.Markers.Add(new SliderMarker(0, L("0 零门槛", "0 Off"), UiTheme.Accent));
            _sldDeadzone.Markers.Add(new SliderMarker(20, L("20 轻稳", "20"), UiTheme.Muted));
            _sldDeadzone.Markers.Add(new SliderMarker(32, L("32 V3P默认", "32 V3P"), UiTheme.Warn));
            _sldDeadzone.Markers.Add(new SliderMarker(40, L("40 V4P默认", "40 V4P"), UiTheme.Err));
            _sldDeadzone.Markers.Add(new SliderMarker(63, L("63 最大", "63"), UiTheme.Muted));

            Action syncComboHighlightFromSliders = () => {
                if (_loadingUi || !_snap.HookActive) return;
                int dzCur = _sldDeadzone != null ? _sldDeadzone.Value : -1;
                int ldCur = _sldLanding != null ? _sldLanding.Value : -1;
                bool dsCur = _chkDownshift != null && _chkDownshift.Checked;
                int match = -1;
                if (dzCur == 40 && ldCur == 32 && !dsCur) match = 0;
                else if (dzCur == 32 && ldCur == 2 && !dsCur) match = 1;
                else if (dzCur == 0 && ldCur == 2 && !dsCur) match = 2;
                else if (dzCur == 0 && ldCur == 0 && !dsCur) match = 3;
                for (int i = 0; i < 4; i++)
                {
                    if (_presetBtns[i] != null && _presetBtns[i].IsActive != (i == match))
                    {
                        _presetBtns[i].IsActive = (i == match);
                        _presetBtns[i].Invalidate();
                    }
                }
            };
            _sldDeadzone.ValueChanged += (s, e) => { _lblDzVal.Text = DescribeDeadzone(_sldDeadzone.Value, _zh); syncComboHighlightFromSliders(); if (!_loadingUi) MarkDirty(true); };

            // 落地平滑滑轨 (0 - 32) — 完整保留全部预设刻度锚点
            _lblLandTitle = new Label { Text = L("落地平滑", "Landing Smooth"), Location = new Point(16, 158), ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold) };
            _lblLandDesc = new Label { Text = L("控制抬鼠放回桌面时的阻尼过滤；越小越干脆，越大越柔和稳重", "Controls damping when landing the mouse; lower = crisper"), Location = new Point(96, 160), ForeColor = UiTheme.Muted, Font = new Font("Microsoft YaHei UI", 8.1f) };
            cAdv.Controls.AddRange(new Control[] { _lblLandTitle, _lblLandDesc });
            _lblLandVal = new Label { Text = "", Location = new Point(CARD_W - 270, 158), Size = new Size(254, 20), ForeColor = UiTheme.Cyan, Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleRight };
            _sldLanding = new SmoothSlider
            {
                Location = new Point(16, 180),
                Size = new Size(CARD_W - 32, 48),
                Minimum = 0,
                Maximum = 32,
                Accent = UiTheme.Cyan,
                FormatBubble = (v) => DescribeLanding(v, _zh)
            };
            _sldLanding.Markers.Add(new SliderMarker(0, L("0 零平滑", "0 Off"), UiTheme.Cyan));
            _sldLanding.Markers.Add(new SliderMarker(2, L("2 V3P默认(等效)", "2 V3P"), UiTheme.Accent));
            _sldLanding.Markers.Add(new SliderMarker(8, L("8 轻柔", "8 Light"), UiTheme.Muted));
            _sldLanding.Markers.Add(new SliderMarker(16, L("16 偏柔", "16 Soft"), UiTheme.Warn));
            _sldLanding.Markers.Add(new SliderMarker(32, L("32 V4P默认", "32 V4P"), UiTheme.Err));
            _sldLanding.ValueChanged += (s, e) => { _lblLandVal.Text = DescribeLanding(_sldLanding.Value, _zh); syncComboHighlightFromSliders(); if (!_loadingUi) MarkDirty(true); };

            // 3 个通俗开关复选框
            _chkDisableRest = new CheckBox { Text = L("禁止传感器休眠（零唤醒延迟）", "Disable Rest (Zero Wake Lag)"), Location = new Point(16, 238), AutoSize = true, ForeColor = UiTheme.Text };
            _chkAngleSnap   = new CheckBox { Text = L("直线修正（拉直抖动 · FPS 建议关）", "Angle Snapping (Keep OFF)"), Location = new Point(316, 238), AutoSize = true, ForeColor = UiTheme.Text };
            _chkDownshift   = new CheckBox { Text = L("低速 CPI 降档（原厂默认关 · 关掉更干脆）", "Low-Speed CPI Downshift (Stock OFF · Keep OFF)"), Location = new Point(648, 238), AutoSize = true, ForeColor = UiTheme.Text };
            _chkDownshift.CheckedChanged += (s, e) => syncComboHighlightFromSliders();

            cAdv.Controls.AddRange(new Control[] {
                _lblHookNotice, _btnToggleDev, _btnRestoreSensor,
                _lblDzVal, _sldDeadzone, _lblLandVal, _sldLanding,
                _chkDisableRest, _chkAngleSnap, _chkDownshift
            });
            p.Controls.Add(cAdv);

            // Card 1b：实时 SPI 寄存器 vs 板载持久槽并排核对（用于验证 16K 异步 / 锁相 / 8K 异步断电生效状态）
            _cardLiveCheck = new CardPanel
            {
                Location = new Point(0, 290),
                Size = new Size(CARD_W, 198),
                CardTitle = L("实时寄存器与板载持久槽核对", "Live SPI vs Onboard Persist Check"),
                CardSubtitle = L("点击「读回实时寄存器」通过真实 SPI (op=2) 与持久槽 (op=4) 并排比对", "Compare live SPI registers (op=2) side-by-side against onboard Flash slot (op=4)")
            };
            _btnReadLiveRegs = MakeMiniBtn(L("🔍 读回实时寄存器（真实 SPI op=2 vs 持久槽 op=4）", "🔍 Read Live Registers (SPI op=2 vs Persist op=4)"), new Point(16, 48), CARD_W - 138);
            _btnReadLiveRegs.Height = 32;
            _btnReadLiveRegs.BackColor = UiTheme.CyanSoft;
            _btnReadLiveRegs.ForeColor = UiTheme.Cyan;
            _btnReadLiveRegs.FlatAppearance.BorderColor = UiTheme.Cyan;
            _btnReadLiveRegs.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold);
            _btnReadLiveRegs.Click += (s, e) => RunSideBySideRegReadback();

            _btnCopyLiveRegs = MakeMiniBtn(L("复制核对", "Copy"), new Point(CARD_W - 112, 48), 96);
            _btnCopyLiveRegs.Height = 32;
            _btnCopyLiveRegs.Click += (s, e) => {
                try
                {
                    string txt = (_lblLiveRegsCol != null ? _lblLiveRegsCol.Text : "") + "\r\n---\r\n" + (_lblPersistRegsCol != null ? _lblPersistRegsCol.Text : "");
                    Clipboard.SetText(txt);
                    SetStatus(L("✓ 已复制「实时寄存器 vs 持久槽」核对结果到剪贴板", "✓ Copied Live vs Persist comparison"), UiTheme.Accent);
                }
                catch { }
            };

            _lblLiveRegsCol = new Label
            {
                Location = new Point(16, 88),
                Size = new Size((CARD_W - 42) / 2, 62),
                BackColor = UiTheme.Bg,
                ForeColor = UiTheme.Muted,
                Padding = new Padding(8, 6, 8, 6),
                Font = new Font("Consolas", 8.7f, FontStyle.Bold),
                Text = L("[实时 SPI 寄存器 · op=2]\r\n尚未读取（点击上方「读回实时寄存器」读取真实硬件值）", "[Live SPI Regs · op=2]\r\nNot read yet (click Read Live Registers above)")
            };

            _lblPersistRegsCol = new Label
            {
                Location = new Point(26 + (CARD_W - 42) / 2, 88),
                Size = new Size((CARD_W - 42) / 2, 62),
                BackColor = UiTheme.Bg,
                ForeColor = UiTheme.Muted,
                Padding = new Padding(8, 6, 8, 6),
                Font = new Font("Consolas", 8.7f, FontStyle.Bold),
                Text = L("[板载持久槽 · op=4]\r\n等待连接读取", "[Onboard Persist Slot · op=4]\r\nWaiting for connection")
            };

            _lblAsyncSafetyHint = new Label
            {
                Location = new Point(16, 158),
                Size = new Size(CARD_W - 32, 30),
                ForeColor = UiTheme.Warn,
                Font = new Font("Microsoft YaHei UI", 8.1f),
                Text = L(
                    "安全与自救：v1.13.00 固件支持 1K/2K/4K/8K/16K 全五档自由开关帧同步（切换后请拔线断电 ≥5 秒生效；充电/低电 Mode E 下可能暂回原厂帧同步）。如遇光标异常或卡死，单靠断电无法清槽：可直接按快捷键 Ctrl+Shift+R 一键清空 8B 持久槽、用键盘 Tab+回车 切换帧同步开关，或在命令行执行 ViperConfig4.exe --clear-persist 后断电 ≥5 秒恢复！",
                    "Safety & Recovery: FW v1.13.00 supports Frame Sync ON/OFF across all 5 tiers (power-cycle OFF 5+s to apply; charging/low-battery Mode E may revert temporarily). If frozen, power-cycling alone will NOT clear Flash: press Ctrl+Shift+R to emergency-clear the 8B slot, use Tab+Space/Enter on toggles, or run 'ViperConfig4.exe --clear-persist' then power-cycle 5+s.")
            };

            _cardLiveCheck.Controls.AddRange(new Control[] { _btnReadLiveRegs, _btnCopyLiveRegs, _lblLiveRegsCol, _lblPersistRegsCol, _lblAsyncSafetyHint });
            p.Controls.Add(_cardLiveCheck);

            // Card 2：无线接收器 3 路独立 LED
            _cardLed = new CardPanel
            {
                Location = new Point(0, 290),
                Size = new Size(CARD_W, 118),
                CardTitle = L("无线接收器 3 路独立 LED", "Wireless Dongle 3-LED Indicators"),
                CardSubtitle = L("接无线接收器 (00E6) 时自动激活", "Active on 00E6 dongle"),
                SubtitleColor = UiTheme.Warn
            };
            string[] ledNames = new[] { L("LED 1（连接状态）", "LED 1 (Connection)"), L("LED 2（电量指示）", "LED 2 (Battery)"), L("LED 3（轮询率指示）", "LED 3 (Polling Rate)") };
            object[] ledOpts = new object[] { L("0 · 关闭", "0 · Off"), L("1 · 连接", "1 · Connection"), L("2 · 电量", "2 · Battery"), L("3 · 轮询率", "3 · Polling Rate"), L("4 · 电量警告", "4 · Low-Bat Alert") };
            int ledColW = (CARD_W - 32 - 32) / 3;
            for (int i = 0; i < 3; i++)
            {
                int lx = 16 + i * (ledColW + 16);
                var lbLed = new Label { Text = ledNames[i], Location = new Point(lx, 48), AutoSize = true, ForeColor = UiTheme.Muted };
                _lblLedTitles[i] = lbLed;
                _cardLed.Controls.Add(lbLed);
                var cb = new DarkComboBox { Location = new Point(lx, 74), Width = ledColW };
                cb.Items.AddRange(ledOpts);
                cb.SelectedIndex = 0;
                _cmbLeds[i] = cb;
                _cardLed.Controls.Add(cb);
            }
            p.Controls.Add(_cardLed);

            // Card 3 & 4：开发者实时 SPI 遥测与寄存器调试器（默认折叠）
            _cardTel = new CardPanel
            {
                Location = new Point(0, 422),
                Size = new Size(CARD_W, 74),
                Visible = false,
                CardTitle = L("寄存器实时遥测（仅开发者）", "Raw Register Telemetry (Dev)"),
                CardSubtitle = L("启动时默认零 SPI 干扰，需看实时底层值请点右侧按钮", "Zero-SPI on startup; click button to probe live regs")
            };
            _lblSensorRegs = new Label { Location = new Point(16, 44), Size = new Size(CARD_W - 160, 22), Font = new Font("Consolas", 8.5f), ForeColor = UiTheme.Muted, Text = "" };
            _btnReadLiveTel = MakeMiniBtn(L("读取实时 SPI", "Probe Live SPI"), new Point(CARD_W - 134, 40), 118);
            _btnReadLiveTel.Click += (s, e) => {
                if (_previewMode || !_snap.Connected || !_snap.HookActive) return;
                int liveHz = _transport.ReadLivePollingRateHz();
                if (liveHz > 0) _snap.PollingRateHz = liveHz;
                if (_transport.ReadLiveSensorRegisters(_snap.Sensor))
                {
                    BindSnapshotToUi();
                    SetStatus(string.Format(L("✓ 已读取实时传感器 SPI 寄存器：{0}", "✓ Live sensor SPI read: {0}"), _snap.Sensor.ModeSummary(_zh, _snap.PollingRateHz)), UiTheme.Accent);
                }
                else SetStatus(L("⚠ 读取实时 SPI 寄存器失败", "⚠ Failed to probe live SPI registers"), UiTheme.Err);
            };
            _cardTel.Controls.Add(_lblSensorRegs);
            _cardTel.Controls.Add(_btnReadLiveTel);
            p.Controls.Add(_cardTel);

            _cardDbg = new CardPanel
            {
                Location = new Point(0, 508),
                Size = new Size(CARD_W, 82),
                Visible = false,
                CardTitle = L("寄存器调试器 (SPI Bank/Reg · 仅开发者)", "SPI Register Debugger (Developers Only)"),
                CardSubtitle = L("普通玩家无需操作 · 默认只读保护，避免误写未知寄存器", "Not needed for daily use · Read-only by default")
            };
            _lblDbgBank = new Label { Text = "Bank:", Location = new Point(16, 49), AutoSize = true, ForeColor = UiTheme.Muted };
            _numDbgBank = MakeNum(0, 31, 0, 1, new Point(62, 46), 60);
            _lblDbgReg = new Label { Text = "Reg(Hex):", Location = new Point(136, 49), AutoSize = true, ForeColor = UiTheme.Muted };
            _numDbgReg = MakeNum(0, 0x7E, 0, 1, new Point(208, 46), 68); _numDbgReg.Hexadecimal = true;
            _lblDbgVal = new Label { Text = "Val(Hex):", Location = new Point(290, 49), AutoSize = true, ForeColor = UiTheme.Muted };
            _numDbgVal = MakeNum(0, 0xFF, 0, 1, new Point(358, 46), 68); _numDbgVal.Hexadecimal = true;
            _cardDbg.Controls.AddRange(new Control[] { _lblDbgBank, _lblDbgReg, _lblDbgVal });
            _btnDbgRead  = MakeMiniBtn(L("读取", "Read"), new Point(442, 44), 68);
            _chkDbgUnlockWrite = new CheckBox { Text = L("解锁写入", "Unlock"), Location = new Point(524, 48), AutoSize = true, ForeColor = UiTheme.Warn };
            _btnDbgWrite = MakeMiniBtn(L("写入", "Write"), new Point(614, 44), 68); _btnDbgWrite.Enabled = false;
            _chkDbgUnlockWrite.CheckedChanged += (s, e) => _btnDbgWrite.Enabled = _chkDbgUnlockWrite.Checked && _snap.HookActive;
            _lblDbgOut = new Label { Location = new Point(698, 48), Size = new Size(220, 22), Font = new Font("Consolas", 9.0f), ForeColor = UiTheme.Accent };

            _btnDbgRead.Click += (s, e) => {
                byte v;
                if (_transport.SpiRead((byte)_numDbgBank.Value, (byte)_numDbgReg.Value, out v))
                {
                    _numDbgVal.Value = v;
                    _lblDbgOut.ForeColor = UiTheme.Accent;
                    _lblDbgOut.Text = string.Format("= 0x{0:X2} ({0})", v);
                }
                else { _lblDbgOut.ForeColor = UiTheme.Err; _lblDbgOut.Text = "READ FAIL"; }
            };
            _btnDbgWrite.Click += (s, e) => {
                byte b = (byte)_numDbgBank.Value, r = (byte)_numDbgReg.Value, v = (byte)_numDbgVal.Value;
                if (_transport.SpiWriteVerified(b, r, v))
                {
                    _lblDbgOut.ForeColor = UiTheme.Accent;
                    _lblDbgOut.Text = string.Format("OK -> 0x{0:X2}", v);
                    ReadSnapshotAndBind();
                }
                else { _lblDbgOut.ForeColor = UiTheme.Err; _lblDbgOut.Text = "WRITE FAIL"; }
            };
            _cardDbg.Controls.AddRange(new Control[] { _numDbgBank, _numDbgReg, _numDbgVal, _btnDbgRead, _chkDbgUnlockWrite, _btnDbgWrite, _lblDbgOut });
            p.Controls.Add(_cardDbg);
        }

        // ====================================================================
        // Page 2 · 动态灵敏度与角度微调（升级自绘 SmoothSlider 替换原生 TrackBar）
        // ====================================================================
        void BuildPageDynamic(Panel p)
        {
            p.AutoScroll = true;

            var cAng = new CardPanel
            {
                Location = new Point(0, 0),
                Size = new Size(CARD_W, 124),
                CardTitle = L("传感器角度微调 (Rotation Angle)", "Sensor Rotation Angle"),
                CardSubtitle = L("原生硬件补偿 (-44° ~ +44°) · b5:0x77 / 0x78", "Native hardware compensation (-44° ~ +44°)")
            };
            _cardAngle = cAng;
            _sldAngle = new SmoothSlider
            {
                Location = new Point(16, 52),
                Size = new Size(CARD_W - 252, 50),
                Minimum = -44,
                Maximum = 44,
                Accent = UiTheme.Accent,
                FormatBubble = (v) => (v > 0 ? "+" : "") + v + "°"
            };
            _sldAngle.Markers.Add(new SliderMarker(-44, "-44°", UiTheme.Muted));
            _sldAngle.Markers.Add(new SliderMarker(-15, "-15°", UiTheme.Muted));
            _sldAngle.Markers.Add(new SliderMarker(0, L("0° 垂直基准", "0° Neutral"), UiTheme.Accent));
            _sldAngle.Markers.Add(new SliderMarker(15, "+15°", UiTheme.Muted));
            _sldAngle.Markers.Add(new SliderMarker(44, "+44°", UiTheme.Muted));
            _sldAngle.SetValueImmediate(0);

            _lblAngleVal = new Label
            {
                Text = "0°",
                Location = new Point(CARD_W - 224, 56),
                Size = new Size(80, 34),
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = UiTheme.Accent,
                TextAlign = ContentAlignment.MiddleCenter
            };
            _btnAngleZero = MakeMiniBtn(L("归零 (0°)", "Reset (0°)"), new Point(CARD_W - 134, 58), 118);
            _sldAngle.ValueChanged += (s, e) => { _lblAngleVal.Text = (_sldAngle.Value > 0 ? "+" : "") + _sldAngle.Value + "°"; if (!_loadingUi) MarkDirty(true); };
            _btnAngleZero.Click += (s, e) => _sldAngle.Value = 0;
            cAng.Controls.AddRange(new Control[] { _sldAngle, _lblAngleVal, _btnAngleZero });
            p.Controls.Add(cAng);

            var cDyn = new CardPanel
            {
                Location = new Point(0, 138),
                Size = new Size(CARD_W, 412),
                CardTitle = L("动态灵敏度与自定义曲线", "Dynamic Sensitivity & Custom Curve"),
                CardSubtitle = L("拖拽控制点调整 0.25x – 3.00x 速度倍率", "Drag nodes to adjust 0.25x – 3.00x multiplier")
            };
            _cardDyn = cDyn;
            _chkDynEn = new CheckBox { Text = L("启用动态灵敏度", "Enable Dynamic Sens"), Location = new Point(16, 54), AutoSize = true, ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold) };
            _lblDynModeTitle = new Label { Text = L("曲线模式:", "Curve Mode:"), Location = new Point(206, 56), AutoSize = true, ForeColor = UiTheme.Muted };
            _cmbDynMode = new DarkComboBox { Location = new Point(292, 52), Width = 176 };
            _cmbDynMode.Items.AddRange(new object[] { L("0 · 经典 (Classic)", "0 · Classic"), L("1 · 自然 (Natural)", "1 · Natural"), L("2 · 跳跃 (Jump)", "2 · Jump"), L("3 · 自定义 (Custom)", "3 · Custom") });
            _cmbDynMode.SelectedIndex = 3;
            _lblDynThreshTitle = new Label { Text = L("起效阈值 (0-250):", "Threshold (0-250):"), Location = new Point(488, 56), AutoSize = true, ForeColor = UiTheme.Muted };
            cDyn.Controls.AddRange(new Control[] { _lblDynModeTitle, _lblDynThreshTitle });
            _numDynThresh = MakeNum(0, 250, 0, 1, new Point(616, 52), 86);
            _btnCurveFlat = MakeMiniBtn(L("重置 1.00x", "Reset 1.00x"), new Point(CARD_W - 134, 50), 118);
            _btnCurveFlat.Click += (s, e) => { for (int i = 0; i < 5; i++) _curveCanvas.Nodes[i] = 1.0f; _curveCanvas.Invalidate(); };

            _curveCanvas = new CurveCanvas { Location = new Point(16, 94), Size = new Size(CARD_W - 32, 300) };
            _cmbDynMode.SelectedIndexChanged += (s, e) => { _curveCanvas.Interactive = (_cmbDynMode.SelectedIndex == 3); _curveCanvas.Invalidate(); };
            cDyn.Controls.AddRange(new Control[] { _chkDynEn, _cmbDynMode, _numDynThresh, _btnCurveFlat, _curveCanvas });
            p.Controls.Add(cDyn);
        }

        // ====================================================================
        // Page 4 · 8K 实测与灵敏度配对
        // ====================================================================
        void BuildPageLab(Panel p)
        {
            p.AutoScroll = true;

            var cRaw = new CardPanel
            {
                Location = new Point(0, 0),
                Size = new Size(CARD_W, 294),
                CardTitle = L("8000Hz Raw Input 帧间隔 & 抖动实测仪", "8000 Hz Raw Input Timing Lab"),
                CardSubtitle = L("微秒级 QPC · 绿虚线为 125 µs (8K) 标准周期 · 关闭采样零后台开销", "Microsecond QPC · Green dashed line = 125 µs (8K) · Zero idle overhead")
            };
            _cardRaw = cRaw;
            _chkRawMeasure = new CheckBox { Text = L("开启实时采样（勾选后请画圈移动鼠标）", "Enable Live Sampling (swirl mouse in circles)"), Location = new Point(16, 50), AutoSize = true, ForeColor = UiTheme.Accent, Font = new Font("Microsoft YaHei UI", 9.3f, FontStyle.Bold) };
            _chkRawMeasure.CheckedChanged += (s, e) => ToggleRawInput(_chkRawMeasure.Checked || (_chkMatchActive != null && _chkMatchActive.Checked));
            _btnRawReset = MakeMiniBtn(L("清零统计", "Reset Stats"), new Point(CARD_W - 118, 46), 102);
            _btnRawReset.Click += (s, e) => {
                _recentIntervalsHead = 0; _recentIntervalsCount = 0; _peakHz = 0; _totalPackets = 0; _lastQpc = 0;
                _timingGraph.ClearSamples(); RefreshTimingUi();
            };
            _lblRawStats = new Label { Location = new Point(16, 80), Size = new Size(CARD_W - 32, 24), Font = new Font("Consolas", 9.5f, FontStyle.Bold), ForeColor = UiTheme.Text, Text = L("当前: 0 Hz | 峰值: 0 Hz | 平均间隔: - us | 抖动(StdDev): - us | 样本: 0", "Live: 0 Hz | Peak: 0 Hz | Avg: - us | Jitter(StdDev): - us | Samples: 0") };
            _timingGraph = new TimingGraph { Location = new Point(16, 110), Size = new Size(CARD_W - 32, 168) };
            cRaw.Controls.AddRange(new Control[] { _chkRawMeasure, _btnRawReset, _lblRawStats, _timingGraph });
            p.Controls.Add(cRaw);

            BuildSensitivityMatcherCard(p, 308);

            var cBtn = new CardPanel
            {
                Location = new Point(0, 448),
                Size = new Size(CARD_W, 236),
                CardTitle = L("板载按键双层映射（只读视图）", "Onboard Button Bindings (Read-Only)"),
                CardSubtitle = L("标准层与 Hypershift 层当前板载动作码", "Current onboard action codes for Layer 0 & Hypershift")
            };
            _cardBtnsRo = cBtn;
            _lvButtons = new ListView
            {
                Location = new Point(16, 48),
                Size = new Size(CARD_W - 32, 172),
                View = View.Details,
                FullRowSelect = true,
                GridLines = false,
                OwnerDraw = true,
                BackColor = UiTheme.Bg,
                ForeColor = UiTheme.Text,
                BorderStyle = BorderStyle.FixedSingle
            };
            UiTheme.ApplyDarkScrollbars(_lvButtons);
            _lvButtons.Columns.Add(L("按键 ID", "Btn ID"), 96);
            _lvButtons.Columns.Add(L("名称", "Name"), 180);
            _lvButtons.Columns.Add(L("标准层 (Layer 0)", "Standard (Layer 0)"), 360);
            _lvButtons.Columns.Add("Hypershift (Layer 1)", 360);
            _lvButtons.DrawColumnHeader += (s, e) => {
                using (var br = new SolidBrush(UiTheme.Card2)) e.Graphics.FillRectangle(br, e.Bounds);
                using (var pen = new Pen(UiTheme.Border)) e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                var r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
                using (var hf = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics, e.Header.Text, hf, r, UiTheme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            };
            _lvButtons.DrawSubItem += (s, e) => {
                Color bg = e.Item.Selected ? UiTheme.AccentSoft : ((e.ItemIndex % 2 == 0) ? UiTheme.Bg : Color.FromArgb(13, 20, 34));
                using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);
                var r = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 10, e.Bounds.Height);
                if (e.ColumnIndex >= 2)
                {
                    using (var cf = new Font("Consolas", 9f))
                        TextRenderer.DrawText(e.Graphics, e.SubItem.Text, cf, r, UiTheme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                }
                else
                {
                    TextRenderer.DrawText(e.Graphics, e.SubItem.Text, Font, r, UiTheme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
                }
            };
            cBtn.Controls.Add(_lvButtons);
            p.Controls.Add(cBtn);
        }

        // ====================================================================
        // Page 5 · 固件与更新中心
        // ====================================================================
        void BuildPageFirmware(Panel p)
        {
            p.AutoScroll = true;

            // 置顶免责条与原厂正品硬件白名单体检卡片
            _cardFwNotice = new CardPanel
            {
                Location = new Point(0, 0),
                Size = new Size(CARD_W, 108),
                CardTitle = L("原厂正品硬件白名单校验 & 刷机须知", "Genuine Hardware Whitelist & Flashing Notice"),
                CardSubtitle = L("7 项硬件级只读校验 · 刷机/回滚前自动拦截非原厂硬件", "7-point hardware check · Auto-blocks non-stock PCBs before flashing"),
                SubtitleColor = UiTheme.Warn
            };
            _lblFwDisclaimer = new Label
            {
                Location = new Point(16, 46),
                Size = new Size(CARD_W - 236, 48),
                ForeColor = UiTheme.Warn,
                Font = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold),
                Text = _zh ? ViperTransport.FLASH_DISCLAIMER_ZH : ViperTransport.FLASH_DISCLAIMER_EN
            };
            _btnVerifyHardware = MakeMiniBtn(L("🔍 原厂硬件白名单校验", "🔍 Hardware Whitelist Check"), new Point(CARD_W - 208, 50), 192);
            _btnVerifyHardware.Height = 36;
            _btnVerifyHardware.BackColor = UiTheme.AccentSoft;
            _btnVerifyHardware.ForeColor = UiTheme.Accent;
            _btnVerifyHardware.FlatAppearance.BorderColor = UiTheme.Accent;
            _btnVerifyHardware.Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold);
            _btnVerifyHardware.Click += (s, e) => RunHardwareWhitelistCheck();
            _cardFwNotice.Controls.AddRange(new Control[] { _lblFwDisclaimer, _btnVerifyHardware });
            p.Controls.Add(_cardFwNotice);

            var cCur = new CardPanel
            {
                Location = new Point(0, 122),
                Size = new Size(CARD_W, 126),
                CardTitle = L("当前设备实时固件版本", "Live Device Firmware Version"),
                CardSubtitle = L("每次连接与刷新自动读取硬件真实版本 · 刷入 v1.10.00+ 固件即可支持 16K 异步（兼容旧版 v1.09.00）", "Auto-queried on connect · FW v1.10.00+ unlocks 16K Async (compatible with v1.09.00)")
            };
            _cardFwCur = cCur;
            _lblFwCurBig = new Label { Location = new Point(16, 48), Size = new Size(640, 30), Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = UiTheme.Accent, Text = L("鼠标固件: 等待检测...", "Mouse FW: Detecting...") };
            _lblFwDongle = new Label { Location = new Point(664, 54), Size = new Size(CARD_W - 680, 22), Font = new Font("Microsoft YaHei UI", 9.2f), ForeColor = UiTheme.Text, TextAlign = ContentAlignment.MiddleRight, Text = L("接收器固件: -", "Dongle FW: -") };
            _lblFwConnHint = new Label { Location = new Point(16, 86), Size = new Size(CARD_W - 32, 24), Font = new Font("Microsoft YaHei UI", 8.8f), ForeColor = UiTheme.Muted, Text = L("连接方式：等待读取...", "Link: Waiting...") };
            cCur.Controls.AddRange(new Control[] { _lblFwCurBig, _lblFwDongle, _lblFwConnHint });
            p.Controls.Add(cCur);

            var cUpd = new CardPanel
            {
                Location = new Point(0, 262),
                Size = new Size(CARD_W, 434),
                CardTitle = L("一键固件更新与回滚原厂", "One-Click Firmware Update & Stock Rollback"),
                CardSubtitle = L("将雷蛇官网原厂更新器直接拖入窗口即可一键完成升级，随时可无损回滚原厂", "Drag official stock updater here to upgrade, or rollback to stock anytime")
            };
            _cardFwUpd = cUpd;
            _lblFwUrlTitle = new Label { Text = L("将雷蛇官网原厂更新器 (v1.04.01_r1.exe) 直接拖入本窗口，或点击右侧按钮选择文件开始更新：", "Drag official Razer updater (v1.04.01_r1.exe) onto this window, or click the button to start:"), Location = new Point(16, 48), ForeColor = UiTheme.Cyan, Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold) };
            cUpd.Controls.Add(_lblFwUrlTitle);
            _txtManifestUrl = new TextBox
            {
                Location = new Point(16, 70),
                Size = new Size(CARD_W - 498, 28),
                BackColor = UiTheme.Input,
                ForeColor = UiTheme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9f)
            };
            _btnCheckUpdate = MakeMiniBtn(L("检查固件更新", "Check Updates"), new Point(CARD_W - 472, 68), 116);
            _btnCheckUpdate.BackColor = UiTheme.AccentSoft; _btnCheckUpdate.ForeColor = UiTheme.Accent;
            _btnCheckUpdate.FlatAppearance.BorderColor = UiTheme.Accent;
            _btnCheckUpdate.Click += (s, e) => CheckFirmwareUpdates(false);

            _btnImportStockFw = MakeMiniBtn(L("选择官方包一键更新", "Update from Stock"), new Point(CARD_W - 348, 68), 192);
            _btnImportStockFw.BackColor = UiTheme.Accent; _btnImportStockFw.ForeColor = Color.FromArgb(6, 18, 22);
            _btnImportStockFw.FlatAppearance.BorderSize = 0;
            _btnImportStockFw.Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold);
            _btnImportStockFw.Click += (s, e) => RunImportStockAndBuildVfw();

            _btnOpenOfficial = MakeMiniBtn(L("雷蛇官方页", "Razer Support"), new Point(CARD_W - 156, 68), 140);
            _btnOpenOfficial.Click += (s, e) => {
                string url = (_manifest != null && !string.IsNullOrEmpty(_manifest.OfficialSupportUrl))
                    ? _manifest.OfficialSupportUrl
                    : "https://mysupport.razer.com/app/answers/detail/a_id/20803/";
                try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch { }
            };

            _lblFwCheckResult = new Label { Location = new Point(16, 106), Size = new Size(CARD_W - 32, 22), Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold), ForeColor = UiTheme.Accent, Text = L("正在加载本地固件更新清单...", "Loading local firmware manifest...") };

            _lblFwRelTitle = new Label { Text = L("可用固件版本:", "Available Releases:"), Location = new Point(16, 140), AutoSize = true, ForeColor = UiTheme.Muted };
            cUpd.Controls.Add(_lblFwRelTitle);
            _cmbReleases = new DarkComboBox { Location = new Point(140, 136), Width = 540 };
            _cmbReleases.SelectedIndexChanged += (s, e) => ShowSelectedReleaseDetails();

            _lblFwSha = new Label { Location = new Point(692, 140), Size = new Size(CARD_W - 708, 22), Font = new Font("Microsoft YaHei UI", 8.6f), ForeColor = UiTheme.Muted, TextAlign = ContentAlignment.MiddleRight };

            _txtChangelog = new TextBox
            {
                Location = new Point(16, 174),
                Size = new Size(CARD_W - 32, 168),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = UiTheme.Bg,
                ForeColor = UiTheme.Text,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Microsoft YaHei UI", 9.1f)
            };
            UiTheme.ApplyDarkScrollbars(_txtChangelog);

            int fwGap = 10;
            int fwW = (CARD_W - 32 - fwGap * 3) / 4;

            _btnDoUpdate = new Button
            {
                Text = L("立即更新所选固件", "Flash Selected FW"),
                Location = new Point(16, 356),
                Size = new Size(fwW, 38),
                BackColor = UiTheme.Accent,
                ForeColor = Color.FromArgb(6, 18, 22),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 9.1f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnDoUpdate.FlatAppearance.BorderSize = 0;
            _btnDoUpdate.Click += (s, e) => RunSelectedFirmwareUpdate();

            _btnDoRollback = new Button
            {
                Text = L("撤销更新 · 回滚原厂 v1.04.01", "Rollback to Stock v1.04.01"),
                Location = new Point(16 + (fwW + fwGap), 356),
                Size = new Size(fwW, 38),
                BackColor = UiTheme.WarnSoft,
                ForeColor = UiTheme.Warn,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnDoRollback.FlatAppearance.BorderColor = UiTheme.Warn;
            _btnDoRollback.FlatAppearance.BorderSize = 1;
            _btnDoRollback.Click += (s, e) => RunRollbackToStock();

            // Bug ①：固件页独立「清空板载高级设置」按钮（仅清 8B 持久槽，保留原厂 DPI/回报率/LOD）
            _btnClearPersist = new Button
            {
                Text = L("清空板载高级设置", "Clear Adv. Settings"),
                Location = new Point(16 + 2 * (fwW + fwGap), 356),
                Size = new Size(fwW, 38),
                BackColor = UiTheme.Card2,
                ForeColor = UiTheme.Cyan,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnClearPersist.FlatAppearance.BorderColor = UiTheme.Cyan;
            _btnClearPersist.FlatAppearance.BorderSize = 1;
            _btnClearPersist.Click += (s, e) => RunClearPersistentSensor();

            _btnCleanTemp = new Button
            {
                Text = L("清理更新器残留", "Clean Updater Temp"),
                Location = new Point(16 + 3 * (fwW + fwGap), 356),
                Size = new Size(fwW, 38),
                BackColor = UiTheme.Input,
                ForeColor = UiTheme.Text,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnCleanTemp.FlatAppearance.BorderColor = UiTheme.Border;
            _btnCleanTemp.FlatAppearance.BorderSize = 1;
            _btnCleanTemp.Click += (s, e) => {
                int removed, remaining;
                FirmwareManager.CleanAllUpdaterTempResidue(null, out removed, out remaining);
                if (remaining > 0)
                    SetStatus(L(string.Format("已清理 {0} 项残留，仍有 {1} 项被占用（请先关闭所有更新器窗口后再点一次）。", removed, remaining),
                                string.Format("Cleaned {0} item(s), {1} still locked (close open updater windows and retry).", removed, remaining)), UiTheme.Warn);
                else if (removed > 0)
                    SetStatus(L(string.Format("✓ 已彻底清理 {0} 项更新器只读临时残留，并去除源文件只读属性，现在可正常打开更新器。", removed),
                                string.Format("✓ Cleaned {0} updater temp residue item(s) and cleared read-only flags.", removed)), UiTheme.Accent);
                else
                    SetStatus(L("✓ %TEMP% 无更新器残留，且已清除更新器源文件只读属性。", "✓ No updater temp residue found; source read-only attributes cleared."), UiTheme.Accent);
            };

            _btnReturnPrevStable = new Button
            {
                Text = L("↩ 回到上一正式版固件", "↩ Return to Previous Stable FW"),
                Location = new Point(16, 404),
                Size = new Size(CARD_W - 32, 38),
                BackColor = UiTheme.CyanSoft,
                ForeColor = UiTheme.Cyan,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft YaHei UI", 9.0f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Visible = false
            };
            _btnReturnPrevStable.FlatAppearance.BorderColor = UiTheme.Cyan;
            _btnReturnPrevStable.FlatAppearance.BorderSize = 1;
            _btnReturnPrevStable.Click += (s, e) => RunReturnToPreviousStable();

            _lblFwFlashWarn = new Label
            {
                Location = new Point(16, 402),
                Size = new Size(CARD_W - 32, 22),
                ForeColor = UiTheme.Muted,
                Font = new Font("Microsoft YaHei UI", 8.2f),
                Text = L("提示：回滚前若补丁在线会自动清空板载高级设置槽（原厂 DPI/回报率/LOD 保留），刷写请保持 USB 有线直连 (00E5)。", "Note: Rollback auto-clears the custom advanced slot if patched FW is online (DPI/polling/LOD preserved). Keep USB (00E5) plugged in.")
            };

            cUpd.Controls.AddRange(new Control[] {
                _txtManifestUrl, _btnCheckUpdate, _btnImportStockFw, _btnOpenOfficial, _lblFwCheckResult,
                _cmbReleases, _lblFwSha, _txtChangelog, _btnDoUpdate, _btnDoRollback, _btnClearPersist, _btnCleanTemp, _btnReturnPrevStable, _lblFwFlashWarn
            });
            p.Controls.Add(cUpd);
        }

        // ====================================================================
        // Page 6 · 独立「设置」页（双栏零滚轮：主题 + 壁纸比例缩放 + 全维度透明度 + 系统加速）
        // ====================================================================
        void BuildPageAppearance(Panel p)
        {
            p.AutoScroll = true;

            // Card 1：主题色自适应与精选预设（紧凑 186px）
            _cardAppTheme = new CardPanel
            {
                Location = new Point(0, 0),
                Size = new Size(CARD_W, 186),
                CardTitle = L("主题色", "Theme Color"),
                CardSubtitle = L("点一下立刻生效 · 换壁纸自动取色", "Instant live apply · Auto-adapt to wallpaper")
            };
            _tglAutoAccent = new ToggleSwitch { Location = new Point(16, 48), OnColor = UiTheme.Accent };
            _tglAutoAccent.SetCheckedSilent(_prefs.AutoAccentFromBg);
            _tglAutoAccent.CheckedChanged += (s, e) => {
                _prefs.AutoAccentFromBg = _tglAutoAccent.Checked;
                RefreshAdaptiveAccentAndApply(true);
            };
            _cardAppTheme.Controls.Add(_tglAutoAccent);
            _lblAutoAccentTitle = new Label
            {
                Text = L("跟随壁纸取色", "Match wallpaper color"),
                Location = new Point(70, 50),
                AutoSize = true,
                ForeColor = UiTheme.Text,
                Font = new Font("Microsoft YaHei UI", 8.9f, FontStyle.Bold)
            };
            _cardAppTheme.Controls.Add(_lblAutoAccentTitle);

            _btnCustomColor = MakeMiniBtn(L("自定义取色...", "Pick Color..."), new Point(CARD_W - 140, 44), 124);
            _btnCustomColor.Height = 28;
            _btnCustomColor.Click += (s, e) => {
                using (var cd = new ColorDialog { Color = UiTheme.Accent, FullOpen = true })
                {
                    if (cd.ShowDialog(this) != DialogResult.OK) return;
                    _prefs.AutoAccentFromBg = false;
                    _tglAutoAccent.SetCheckedSilent(false);
                    _prefs.AccentRgb = cd.Color.ToArgb();
                    RefreshAdaptiveAccentAndApply(true);
                }
            };
            _cardAppTheme.Controls.Add(_btnCustomColor);

            int swW = (CARD_W - 32 - 36) / 4;
            for (int i = 0; i < 8; i++)
            {
                int idx = i;
                int col = i % 4, row = i / 4;
                var sw = new ThemeSwatchButton
                {
                    Location = new Point(16 + col * (swW + 12), 84 + row * 48),
                    Size = new Size(swW, 40),
                    SwatchColor = UiTheme.PresetColors[i],
                    SwatchName = _zh ? UiTheme.PresetNamesZh[i] : UiTheme.PresetNamesEn[i]
                };
                sw.Click += (s, e) => {
                    _prefs.AutoAccentFromBg = false;
                    _tglAutoAccent.SetCheckedSilent(false);
                    _prefs.AccentRgb = UiTheme.PresetColors[idx].ToArgb();
                    RefreshAdaptiveAccentAndApply(true);
                };
                _themeSwatches[i] = sw;
                _cardAppTheme.Controls.Add(sw);
            }
            p.Controls.Add(_cardAppTheme);

            // 下方双栏（左：自定义壁纸与比例缩放；右：全维度透明度与边框流光）
            int setHalfW = (CARD_W - 16) / 2;

            // Card 2（左栏）：自定义壁纸、3 颗直选比例按钮与构图缩放
            _cardAppBg = new CardPanel
            {
                Location = new Point(0, 198),
                Size = new Size(setHalfW, 290),
                CardTitle = L("自定义壁纸与缩放构图", "Wallpaper & Zoom / Pan"),
                CardSubtitle = L("拖拽实时预览", "Live preview")
            };
            _btnPickBg = MakeMiniBtn(L("选择壁纸图片", "Choose Image"), new Point(16, 48), 124);
            _btnPickBg.Height = 30;
            _btnPickBg.BackColor = UiTheme.AccentSoft; _btnPickBg.ForeColor = UiTheme.Accent; _btnPickBg.FlatAppearance.BorderColor = UiTheme.Accent;
            _btnPickBg.Click += (s, e) => PickCustomWallpaper();

            _btnClearBg = MakeMiniBtn(L("清除壁纸", "Clear"), new Point(148, 48), 86);
            _btnClearBg.Height = 30;
            _btnClearBg.Click += (s, e) => ClearCustomWallpaper();

            _btnResetBgTransform = MakeMiniBtn(L("复位 100% 居中", "Reset Zoom"), new Point(242, 48), 116);
            _btnResetBgTransform.Height = 30;
            _btnResetBgTransform.Click += (s, e) => {
                _prefs.BgZoomPct = 100; _prefs.BgOffsetX = 0; _prefs.BgOffsetY = 0;
                _sldAppZoom.SetValueImmediate(100);
                _sldAppOffX.SetValueImmediate(0);
                _sldAppOffY.SetValueImmediate(0);
                SyncAppearancePageUi();
                RebuildWallpaperCache();
                _prefs.Save();
            };

            _lblAppBgPath = new Label
            {
                Location = new Point(16, 84),
                Size = new Size(setHalfW - 32, 18),
                ForeColor = UiTheme.Muted,
                Font = new Font("Microsoft YaHei UI", 8.0f),
                AutoEllipsis = true,
                Text = ""
            };
            _cardAppBg.Controls.AddRange(new Control[] { _btnPickBg, _btnClearBg, _btnResetBgTransform, _lblAppBgPath });

            // 3 颗直观比例直选按钮（告别反人类下拉框）
            _lblAppFitTitle = new Label { Text = L("比例模式（一键切换）", "Aspect Ratio Mode"), Location = new Point(16, 108), AutoSize = true, ForeColor = UiTheme.Muted, Font = new Font("Microsoft YaHei UI", 8.2f) };
            _cardAppBg.Controls.Add(_lblAppFitTitle);
            string[] fitLabels = {
                L("填充裁切 (保比例)", "Cover (Ratio)"),
                L("完整显示 (保比例)", "Contain (Ratio)"),
                L("拉伸铺满", "Stretch")
            };
            int fBtnW = (setHalfW - 32 - 12) / 3;
            for (int i = 0; i < 3; i++)
            {
                int modeIdx = i;
                var fb = MakeMiniBtn(fitLabels[i], new Point(16 + i * (fBtnW + 6), 128), fBtnW);
                fb.Height = 30;
                fb.Font = new Font("Microsoft YaHei UI", 8.1f, FontStyle.Bold);
                fb.Click += (s, e) => {
                    _prefs.BgFitMode = modeIdx;
                    SyncAppearancePageUi();
                    RebuildWallpaperCache();
                    _prefs.Save();
                };
                _fitModeBtns[i] = fb;
                _cardAppBg.Controls.Add(fb);
            }

            // 图像缩放滑轨 (50% - 250%)
            _lblAppZoomTitle = new Label { Text = L("图像缩放比例", "Image Zoom"), Location = new Point(16, 170), AutoSize = true, ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.5f) };
            _lblAppZoomVal = new Label { Location = new Point(setHalfW - 110, 170), Size = new Size(94, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = UiTheme.Accent, Font = new Font("Consolas", 9.0f, FontStyle.Bold) };
            _sldAppZoom = new SmoothSlider { Location = new Point(16, 190), Size = new Size(setHalfW - 32, 26), Minimum = 50, Maximum = 250, Compact = true, Accent = UiTheme.Accent };
            _sldAppZoom.SetValueImmediate(_prefs.BgZoomPct);
            _sldAppZoom.ValueChanged += (s, e) => {
                _prefs.BgZoomPct = _sldAppZoom.Value;
                _lblAppZoomVal.Text = _prefs.BgZoomPct + "%";
                RebuildWallpaperCache();
                _prefs.Save();
            };

            // 水平 / 垂直偏移并排双滑轨
            int subHalf = (setHalfW - 32 - 14) / 2;
            _lblAppOffXTitle = new Label { Text = L("水平位置 (X)", "Pan X"), Location = new Point(16, 226), AutoSize = true, ForeColor = UiTheme.Muted, Font = new Font("Microsoft YaHei UI", 8.2f) };
            _lblAppOffXVal = new Label { Location = new Point(16 + subHalf - 64, 226), Size = new Size(64, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = UiTheme.Cyan, Font = new Font("Consolas", 8.4f, FontStyle.Bold) };
            _sldAppOffX = new SmoothSlider { Location = new Point(16, 246), Size = new Size(subHalf, 24), Minimum = -100, Maximum = 100, Compact = true, Accent = UiTheme.Cyan };
            _sldAppOffX.SetValueImmediate(_prefs.BgOffsetX);
            _sldAppOffX.ValueChanged += (s, e) => {
                _prefs.BgOffsetX = _sldAppOffX.Value;
                _lblAppOffXVal.Text = (_prefs.BgOffsetX > 0 ? "+" : "") + _prefs.BgOffsetX + "%";
                RebuildWallpaperCache();
                _prefs.Save();
            };

            int rxOff = 16 + subHalf + 14;
            _lblAppOffYTitle = new Label { Text = L("垂直位置 (Y)", "Pan Y"), Location = new Point(rxOff, 226), AutoSize = true, ForeColor = UiTheme.Muted, Font = new Font("Microsoft YaHei UI", 8.2f) };
            _lblAppOffYVal = new Label { Location = new Point(rxOff + subHalf - 64, 226), Size = new Size(64, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = UiTheme.Cyan, Font = new Font("Consolas", 8.4f, FontStyle.Bold) };
            _sldAppOffY = new SmoothSlider { Location = new Point(rxOff, 246), Size = new Size(subHalf, 24), Minimum = -100, Maximum = 100, Compact = true, Accent = UiTheme.Cyan };
            _sldAppOffY.SetValueImmediate(_prefs.BgOffsetY);
            _sldAppOffY.ValueChanged += (s, e) => {
                _prefs.BgOffsetY = _sldAppOffY.Value;
                _lblAppOffYVal.Text = (_prefs.BgOffsetY > 0 ? "+" : "") + _prefs.BgOffsetY + "%";
                RebuildWallpaperCache();
                _prefs.Save();
            };
            _cardAppBg.Controls.AddRange(new Control[] { _lblAppZoomTitle, _lblAppZoomVal, _sldAppZoom, _lblAppOffXTitle, _lblAppOffXVal, _sldAppOffX, _lblAppOffYTitle, _lblAppOffYVal, _sldAppOffY });
            p.Controls.Add(_cardAppBg);

            // Card 3（右栏）：全维度透明度与边框流光（全部 0%-100% 直观百分比）
            int alphaX = setHalfW + 16;
            int alphaW = CARD_W - alphaX;
            _cardAppAlpha = new CardPanel
            {
                Location = new Point(alphaX, 198),
                Size = new Size(alphaW, 290),
                CardTitle = L("透明度与边框精细调节", "Opacity & Border Tuning"),
                CardSubtitle = L("卡片 / 边框 / 选项全可调", "Cards · Borders · Controls")
            };

            // 1. 背景暗化
            _lblAppDimTitle = new Label { Text = L("壁纸暗化遮罩（越高文字越清晰）", "Wallpaper Dimming"), Location = new Point(16, 48), AutoSize = true, ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.3f) };
            _lblAppDimVal = new Label { Location = new Point(alphaW - 96, 48), Size = new Size(80, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = UiTheme.Accent, Font = new Font("Consolas", 8.8f, FontStyle.Bold) };
            _sldAppDim = new SmoothSlider { Location = new Point(16, 66), Size = new Size(alphaW - 32, 22), Minimum = 60, Maximum = 240, Compact = true, Accent = UiTheme.Accent };
            _sldAppDim.SetValueImmediate(_prefs.BgDimAlpha);
            _sldAppDim.ValueChanged += (s, e) => {
                _prefs.BgDimAlpha = _sldAppDim.Value;
                _lblAppDimVal.Text = (int)Math.Round(_prefs.BgDimAlpha * 100.0 / 255.0) + "%";
                RebuildWallpaperCache();
                _prefs.Save();
            };

            // 2. 卡片不透明度
            _lblAppCardTitle = new Label { Text = L("卡片不透明度", "Card Opacity"), Location = new Point(16, 94), AutoSize = true, ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.3f) };
            _lblAppCardVal = new Label { Location = new Point(alphaW - 96, 94), Size = new Size(80, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = UiTheme.Cyan, Font = new Font("Consolas", 8.8f, FontStyle.Bold) };
            _sldAppCard = new SmoothSlider { Location = new Point(16, 112), Size = new Size(alphaW - 32, 22), Minimum = 80, Maximum = 255, Compact = true, Accent = UiTheme.Cyan };
            _sldAppCard.SetValueImmediate(_prefs.CardAlpha);
            _sldAppCard.ValueChanged += (s, e) => {
                _prefs.CardAlpha = _sldAppCard.Value;
                _lblAppCardVal.Text = (int)Math.Round(_prefs.CardAlpha * 100.0 / 255.0) + "%";
                UiTheme.CardOpacity = _prefs.CardAlpha;
                InvalidateAllPages();
                _prefs.Save();
            };

            // 3. 边框透明度 (0% ~ 100%)
            _lblAppBorderAlphaTitle = new Label { Text = L("边框透明度（拉到 0% 隐藏所有边框）", "Border Opacity (0% = Borderless)"), Location = new Point(16, 140), AutoSize = true, ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.3f) };
            _lblAppBorderAlphaVal = new Label { Location = new Point(alphaW - 96, 140), Size = new Size(80, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = UiTheme.Accent, Font = new Font("Consolas", 8.8f, FontStyle.Bold) };
            _sldAppBorderAlpha = new SmoothSlider { Location = new Point(16, 158), Size = new Size(alphaW - 32, 22), Minimum = 0, Maximum = 255, Compact = true, Accent = UiTheme.Accent };
            _sldAppBorderAlpha.SetValueImmediate(_prefs.BorderAlpha);
            _sldAppBorderAlpha.ValueChanged += (s, e) => {
                _prefs.BorderAlpha = _sldAppBorderAlpha.Value;
                _lblAppBorderAlphaVal.Text = (int)Math.Round(_prefs.BorderAlpha * 100.0 / 255.0) + "%";
                UiTheme.BorderAlpha = _prefs.BorderAlpha;
                Invalidate();
                InvalidateAllPages();
                _prefs.Save();
            };

            // 4. 选项 / 控件透明度 (35% ~ 100%)
            _lblAppCtlAlphaTitle = new Label { Text = L("选项 / 按钮不透明度", "Controls / Options Opacity"), Location = new Point(16, 186), AutoSize = true, ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.3f) };
            _lblAppCtlAlphaVal = new Label { Location = new Point(alphaW - 96, 186), Size = new Size(80, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = UiTheme.Cyan, Font = new Font("Consolas", 8.8f, FontStyle.Bold) };
            _sldAppCtlAlpha = new SmoothSlider { Location = new Point(16, 204), Size = new Size(alphaW - 32, 22), Minimum = 90, Maximum = 255, Compact = true, Accent = UiTheme.Cyan };
            _sldAppCtlAlpha.SetValueImmediate(_prefs.ControlAlpha);
            _sldAppCtlAlpha.ValueChanged += (s, e) => {
                _prefs.ControlAlpha = _sldAppCtlAlpha.Value;
                _lblAppCtlAlphaVal.Text = (int)Math.Round(_prefs.ControlAlpha * 100.0 / 255.0) + "%";
                UiTheme.ControlAlpha = _prefs.ControlAlpha;
                InvalidateAllPages();
                _prefs.Save();
            };

            // 5. 边框主题流光染色
            _lblAppBorderTitle = new Label { Text = L("边框主题色强度", "Border Theme Tint"), Location = new Point(16, 232), AutoSize = true, ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.3f) };
            _lblAppBorderVal = new Label { Location = new Point(alphaW - 96, 232), Size = new Size(80, 18), TextAlign = ContentAlignment.MiddleRight, ForeColor = UiTheme.Accent, Font = new Font("Consolas", 8.8f, FontStyle.Bold) };
            _sldAppBorder = new SmoothSlider { Location = new Point(16, 250), Size = new Size(alphaW - 32, 22), Minimum = 0, Maximum = 100, Compact = true, Accent = UiTheme.Accent };
            _sldAppBorder.SetValueImmediate(_prefs.BorderTintPct);
            _sldAppBorder.ValueChanged += (s, e) => {
                _prefs.BorderTintPct = _sldAppBorder.Value;
                _lblAppBorderVal.Text = _prefs.BorderTintPct + "%";
                RefreshAdaptiveAccentAndApply(true);
            };

            _cardAppAlpha.Controls.AddRange(new Control[] {
                _lblAppDimTitle, _lblAppDimVal, _sldAppDim,
                _lblAppCardTitle, _lblAppCardVal, _sldAppCard,
                _lblAppBorderAlphaTitle, _lblAppBorderAlphaVal, _sldAppBorderAlpha,
                _lblAppCtlAlphaTitle, _lblAppCtlAlphaVal, _sldAppCtlAlpha,
                _lblAppBorderTitle, _lblAppBorderVal, _sldAppBorder
            });
            p.Controls.Add(_cardAppAlpha);

            // Card 3b：右下角系统托盘与 Windows 开机自启
            _cardAppTray = new CardPanel
            {
                Location = new Point(0, 500),
                Size = new Size(CARD_W, 178),
                CardTitle = L("右下角系统托盘与开机自启", "System Tray & Windows Auto-Start"),
                CardSubtitle = L("粉色小猫头托盘图标 · 0% 待机 CPU · 免管理员权限", "Tray icon · 0% idle CPU · No admin required")
            };
            _tglMinToTray = new ToggleSwitch { Location = new Point(16, 48), OnColor = UiTheme.Accent };
            _tglMinToTray.CheckedChanged += (s, e) => {
                if (_loadingUi) return;
                _prefs.MinimizeToTray = _tglMinToTray.Checked;
                _prefs.Save();
                SyncTrayAndStartupUi();
                SetStatus(_prefs.MinimizeToTray
                    ? L("✓ 已开启：最小化或点右上角 × 将收进右下角任务栏托盘（右键托盘图标可彻底退出）", "✓ Enabled: Minimize or Close hides to system tray (right-click tray icon to exit)")
                    : L("✓ 已关闭：点击右上角 × 将直接退出程序", "✓ Disabled: Close button exits the app directly"), UiTheme.Accent);
            };
            _lblMinToTrayTitle = new Label
            {
                Text = L("最小化 / 点击右上角 × 时收进右下角任务栏托盘（不退出，单击或双击托盘图标恢复）", "Minimize / Close to system tray instead of exiting (click tray icon to restore)"),
                Location = new Point(72, 50), ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold)
            };
            _btnTrayNow = MakeMiniBtn(L("立即收进托盘", "Hide to Tray"), new Point(CARD_W - 140, 46), 124);
            _btnTrayNow.Height = 28;
            _btnTrayNow.BackColor = UiTheme.CyanSoft; _btnTrayNow.ForeColor = UiTheme.Cyan; _btnTrayNow.FlatAppearance.BorderColor = UiTheme.Cyan;
            _btnTrayNow.Click += (s, e) => HideToTray(true);

            _tglStartWithWin = new ToggleSwitch { Location = new Point(16, 86), OnColor = UiTheme.Accent };
            _tglStartWithWin.CheckedChanged += (s, e) => {
                if (_loadingUi) return;
                SetWindowsAutoStart(_tglStartWithWin.Checked);
            };
            _lblStartWithWinTitle = new Label
            {
                Text = L("Windows 开机自动启动（写入当前用户 HKCU\\...\\Run，移动 .exe 后启动自动更新路径）", "Start automatically with Windows (HKCU Run, auto-updates path if .exe moved)"),
                Location = new Point(72, 88), ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold)
            };

            _tglStartInTray = new ToggleSwitch { Location = new Point(16, 120), OnColor = UiTheme.Cyan };
            _tglStartInTray.CheckedChanged += (s, e) => {
                if (_loadingUi) return;
                _prefs.StartMinimizedToTray = _tglStartInTray.Checked;
                _prefs.Save();
                if (!_previewMode && WinStartupHelper.IsEnabled("ViperConfig4"))
                {
                    string err;
                    WinStartupHelper.SetEnabled("ViperConfig4", true, _prefs.StartMinimizedToTray, out err);
                }
                SetStatus(_prefs.StartMinimizedToTray
                    ? L("✓ 开机自启时将静默收进右下角托盘（--tray），不弹出窗口打扰桌面", "✓ Auto-start will launch silently in system tray (--tray)")
                    : L("✓ 开机自启时将直接显示主窗口", "✓ Auto-start will show the main window"), UiTheme.Cyan);
            };
            _lblStartInTrayTitle = new Label
            {
                Text = L("开机自启时静默收进右下角托盘（--tray 参数，默认推荐开启）", "Start silently minimized to system tray on Windows boot (--tray, recommended)"),
                Location = new Point(72, 122), ForeColor = UiTheme.Muted, Font = new Font("Microsoft YaHei UI", 8.4f)
            };
            _lblTrayHint = new Label
            {
                Text = L("提示：本工具绝不拦截 Windows 关机/重启；板载参数已写入鼠标 Flash，不开机自启同样生效（仅需软件宏或随手微调时建议开启托盘/自启）。",
                         "Tip: Never blocks Windows shutdown. Onboard mouse settings persist in Flash even without auto-start."),
                Location = new Point(16, 150), ForeColor = UiTheme.Dim, Font = new Font("Microsoft YaHei UI", 7.9f)
            };
            _cardAppTray.Controls.AddRange(new Control[] {
                _tglMinToTray, _lblMinToTrayTitle, _btnTrayNow,
                _tglStartWithWin, _lblStartWithWinTitle,
                _tglStartInTray, _lblStartInTrayTitle, _lblTrayHint
            });
            p.Controls.Add(_cardAppTray);

            // Card 4：Windows 系统竞技设置 & 窗口大小/默认外观重置
            _cardAppSys = new CardPanel
            {
                Location = new Point(0, 692),
                Size = new Size(CARD_W, 126),
                CardTitle = L("Windows 竞技系统设置与重置", "Windows Gaming Settings & Reset"),
                CardSubtitle = L("修改系统设置即刻生效 · 无需重启电脑", "Applies immediately")
            };
            _lblWinEppSys = new Label
            {
                Location = new Point(16, 48),
                Size = new Size(CARD_W - 230, 28),
                Font = new Font("Microsoft YaHei UI", 8.8f, FontStyle.Bold),
                ForeColor = UiTheme.Text
            };
            _btnForceOffEppSys = MakeMiniBtn(L("一键强行关闭加速", "Force Disable Accel"), new Point(CARD_W - 200, 46), 128);
            _btnForceOffEppSys.Height = 28;
            _btnForceOffEppSys.BackColor = UiTheme.ErrSoft;
            _btnForceOffEppSys.ForeColor = UiTheme.Err;
            _btnForceOffEppSys.FlatAppearance.BorderColor = UiTheme.Err;
            _btnForceOffEppSys.Click += (s, e) => SetWindowsPointerPrecision(false);

            _tglWinEppSys = new ToggleSwitch { Location = new Point(CARD_W - 62, 49), OnColor = UiTheme.Err };
            _tglWinEppSys.CheckedChanged += (s, e) => { if (!_loadingUi) SetWindowsPointerPrecision(_tglWinEppSys.Checked); };

            _tglUiAnim = new ToggleSwitch { Location = new Point(16, 84), OnColor = UiTheme.Accent };
            _tglUiAnim.SetCheckedSilent(_prefs.EnableUiAnimations);
            _tglUiAnim.CheckedChanged += (s, e) => {
                if (_loadingUi) return;
                _prefs.EnableUiAnimations = _tglUiAnim.Checked;
                UiTheme.AnimationsEnabled = _prefs.EnableUiAnimations;
                _prefs.Save();
                SetStatus(_prefs.EnableUiAnimations
                    ? L("✓ 已开启界面丝滑动画与平滑缩放（静止自动停表，待机 0% CPU）", "✓ Smooth UI animations & scaling enabled (0% idle CPU)")
                    : L("✓ 已关闭界面动画效果（切页与控件切换改为瞬时无动画模式）", "✓ UI animations disabled (instant response mode)"), UiTheme.Accent);
            };
            _lblUiAnimTitle = new Label
            {
                Text = L("界面丝滑动画与平滑缩放（切页滑入 / 导航流光指示条 / 控件 60fps 缓动 / 平滑缩放重置）", "Smooth UI Animations & Scaling (page transitions, dock indicator, 60fps easing)"),
                Location = new Point(72, 86), ForeColor = UiTheme.Text, Font = new Font("Microsoft YaHei UI", 8.6f, FontStyle.Bold)
            };

            _lblVerifiedDevInfo = new Label
            {
                Location = new Point(16, 120), ForeColor = UiTheme.Muted, Font = new Font("Microsoft YaHei UI", 8.4f),
                Text = ""
            };
            _btnResetVerifiedDevs = MakeMiniBtn(L("清除新机认证记录", "Reset Verified Gate"), new Point(CARD_W - 180, 118), 164);
            _btnResetVerifiedDevs.Height = 28;
            _btnResetVerifiedDevs.BackColor = UiTheme.WarnSoft;
            _btnResetVerifiedDevs.ForeColor = UiTheme.Warn;
            _btnResetVerifiedDevs.FlatAppearance.BorderColor = UiTheme.Warn;
            _btnResetVerifiedDevs.Click += (s, e) => {
                if (MessageBox.Show(this,
                    L("确认清除本机已通过的原厂设备认证记录？\n\n清除后，下次点开驱动（或重新插拔鼠标）将再次触发「新机强制原厂硬件验证」弹窗。",
                      "Clear verified genuine mouse records?\n\nNext launch will trigger the mandatory genuine hardware verification gate again."),
                    L("重置新机认证记录", "Reset Hardware Verification Gate"),
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                _prefs.ClearVerifiedDevices();
                _prefs.Save();
                SyncAnimAndVerifyUi();
                SetStatus(L("✓ 已清除原厂设备认证记录，下次启动驱动将强制重新验证新机。", "✓ Cleared verified records; next launch will require hardware verification."), UiTheme.Warn);
            };

            _btnResetWin = MakeMiniBtn(L("重置适配窗口尺寸", "Reset Adaptive Window"), new Point(16, 156), 196);
            _btnResetWin.Height = 28;
            _btnResetWin.Click += (s, e) => AnimateResetWindowBounds();

            _btnResetVisual = MakeMiniBtn(L("一键恢复默认外观与透明度", "Reset Visual Defaults"), new Point(224, 84), 204);
            _btnResetVisual.Height = 28;
            _btnResetVisual.Click += (s, e) => {
                _prefs.BgDimAlpha = 165; _prefs.CardAlpha = 212; _prefs.BorderAlpha = 215; _prefs.ControlAlpha = 220; _prefs.BorderTintPct = 36;
                _sldAppDim.SetValueImmediate(_prefs.BgDimAlpha);
                _sldAppCard.SetValueImmediate(_prefs.CardAlpha);
                _sldAppBorderAlpha.SetValueImmediate(_prefs.BorderAlpha);
                _sldAppCtlAlpha.SetValueImmediate(_prefs.ControlAlpha);
                _sldAppBorder.SetValueImmediate(_prefs.BorderTintPct);
                UiTheme.CardOpacity = _prefs.CardAlpha;
                UiTheme.BorderAlpha = _prefs.BorderAlpha;
                UiTheme.ControlAlpha = _prefs.ControlAlpha;
                RebuildWallpaperCache();
                RefreshAdaptiveAccentAndApply(true);
                SetStatus(L("✓ 已恢复默认透明度与边框流光设置", "✓ Visual defaults restored"), UiTheme.Accent);
            };

            _cardAppSys.Controls.AddRange(new Control[] { _lblWinEppSys, _btnForceOffEppSys, _tglWinEppSys, _tglUiAnim, _lblUiAnimTitle, _lblVerifiedDevInfo, _btnResetVerifiedDevs, _btnResetWin, _btnResetVisual });
            p.Controls.Add(_cardAppSys);

            SyncAppearancePageUi();
            SyncTrayAndStartupUi();
            SyncAnimAndVerifyUi();
            SyncWindowsEppUi();
        }
    }
}
