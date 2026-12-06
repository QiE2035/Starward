using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Starward.Core;
using Starward.Core.GameRecord;
using Starward.Linux.GameRecord;

namespace Starward.LinuxApp.Pages;

/// <summary>
/// Battle records: roles bound to a cookie, and the game's real-time stamina note.
/// </summary>
/// <remarks>
/// <para>
/// The protocol is entirely <c>Starward.Core.GameRecord</c>; this page is the part that did not exist on Linux
/// yet. The cookie is typed or pasted because reading it out of a browser profile is a separate, riskier job
/// and the record API needs nothing else.
/// </para>
/// <para>
/// Only the note of the currently selected game is fetched: the three note shapes have nothing in common
/// beyond "stamina", so they are formatted separately instead of being flattened into one model.
/// </para>
/// </remarks>
public sealed partial class GameRecordPage : PageBase
{
    private readonly GameRecordService _service = new();
    private readonly List<GameRecordRole> _roles = [];
    private GameBiz _biz;

    public GameRecordPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _biz = HasGame ? CurrentGameBiz : new GameBiz(GameBiz.hk4e_cn);
        GameLabel.Text = $"{_biz.Value} · 读取米游社战绩需要登录后的 Cookie。";

        if (!GameRecordService.Supports(_biz))
        {
            RolesButton.IsEnabled = false;
            StatusText.Text = $"{_biz.Value} 没有战绩接口。";
        }
    }


    /// <summary>Fills the cookie box and fetches roles, for headless captures.</summary>
    public void ProbeRoles(string cookie)
    {
        CookieBox.Text = cookie;
        _ = LoadRolesAsync();
    }


    private void OnRolesClick(object sender, RoutedEventArgs e) => _ = LoadRolesAsync();


    private void OnNoteClick(object sender, RoutedEventArgs e) => _ = LoadNoteAsync();


    private async Task LoadRolesAsync()
    {
        string cookie = CookieBox.Text.Trim();
        if (cookie.Length == 0)
        {
            StatusText.Text = "先粘贴 Cookie。";
            return;
        }

        RolesButton.IsEnabled = false;
        Progress.IsActive = true;
        StatusText.Text = "正在读取角色…";

        try
        {
            IReadOnlyList<GameRecordRole> roles = await _service.GetRolesAsync(_biz, cookie);

            _roles.Clear();
            _roles.AddRange(roles);
            RoleList.ItemsSource = roles.Select(x => new RoleRow
            {
                Title = $"{x.Nickname} · {x.Level} 级",
                Detail = $"{x.RegionName} · UID {x.Uid} · {x.GameBiz}",
            }).ToList();

            RolesSection.Visibility = roles.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            NoteButton.IsEnabled = roles.Count > 0;
            StatusText.Text = roles.Count == 0 ? "这个 Cookie 下没有该游戏的角色。" : $"读到 {roles.Count} 个角色。";
        }
        catch (GameRecordException ex)
        {
            StatusText.Text = ex.Message;
            RolesSection.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or NotSupportedException)
        {
            StatusText.Text = "接口不可用：" + ex.Message;
        }
        finally
        {
            Progress.IsActive = false;
            RolesButton.IsEnabled = true;
        }
    }


    private async Task LoadNoteAsync()
    {
        GameRecordRole? role = _roles.FirstOrDefault();
        if (role is null)
        {
            StatusText.Text = "先读取角色。";
            return;
        }

        NoteButton.IsEnabled = false;
        Progress.IsActive = true;

        try
        {
            NoteText.Text = _biz.Game switch
            {
                "hk4e" => Describe(await _service.GetGenshinNoteAsync(role)),
                "hkrpg" => Describe(await _service.GetStarRailNoteAsync(role)),
                "nap" => Describe(await _service.GetZZZNoteAsync(role)),
                _ => "这个游戏没有便笺。",
            };
            NoteSection.Visibility = Visibility.Visible;
            StatusText.Text = $"便笺已刷新（{role.Nickname}）。";
        }
        catch (GameRecordException ex)
        {
            StatusText.Text = ex.Message;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or NotSupportedException)
        {
            StatusText.Text = "接口不可用：" + ex.Message;
        }
        finally
        {
            Progress.IsActive = false;
            NoteButton.IsEnabled = true;
        }
    }


    private static string Describe(Starward.Core.GameRecord.Genshin.DailyNote.GenshinDailyNote note)
        => $"""
            树脂 {note.CurrentResin}/{note.MaxResin}，{note.ResinRecoveryTime}
            委托 {note.FinishedTaskNum}/{note.TotalTaskNum} · 探索派遣 {note.CurrentExpeditionNum}/{note.MaxExpeditionNum}
            洞天宝钱 {note.CurrentHomeCoin}/{note.MaxHomeCoin} · 周本 {note.RemainResinDiscountNum}/{note.ResinDiscountNumLimit}
            """;


    private static string Describe(Starward.Core.GameRecord.StarRail.DailyNote.StarRailDailyNote note)
        => $"""
            开拓力 {note.CurrentStamina}/{note.MaxStamina}，{note.StaminaRecoverTime} 后回满
            每日实训 {note.CurrentTrainScore}/{note.MaxTrainScore} · 历战余响 {note.WeeklyCocoonCnt}/{note.WeeklyCocoonLimit}
            派遣 {note.AcceptedExpeditionNum}/{note.TotalExpeditionNum}
            """;


    private static string Describe(Starward.Core.GameRecord.ZZZ.DailyNote.ZZZDailyNote note)
        => $"""
            电量 {note.Energy.Progress.Current}/{note.Energy.Progress.Max}，{note.Energy.Restore} 后回满
            体力 {note.Vitality.Current}/{note.Vitality.Max} · 录像店 {note.VhsSale.SaleState}
            刮刮卡 {note.CardSign}
            """;


    public sealed class RoleRow
    {
        public string Title { get; init; } = string.Empty;

        public string Detail { get; init; } = string.Empty;
    }
}
