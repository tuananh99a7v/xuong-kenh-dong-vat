using XuongKenh.Api.Domain;
using XuongKenh.Api.Services.Render;

namespace XuongKenh.Tests;

public class EditPlannerTests
{
    private static readonly PlanClip ReadyClip = new(0, 5000, MediaKind.Video, MediaStatus.Ready, 5000, "CC BY");

    [Fact]
    public void Canh_2000ms_nghi_250ms_ra_68_khung()
    {
        var scene = new PlanScene(Guid.NewGuid(), "Một câu", 2000, MediaStatus.Ready, false, [ReadyClip]);
        var (results, _, _) = EditPlanner.Build([scene], pauseMs: 250);
        Assert.Equal(68, Assert.Single(results).Frames);
    }

    [Fact]
    public void Canh_khong_loi_hai_clip_1000ms_ra_60_khung()
    {
        var clips = new List<PlanClip> { ReadyClip with { DurationMs = 1000 }, ReadyClip with { DurationMs = 1000 } };
        var scene = new PlanScene(Guid.NewGuid(), "", null, null, false, clips);
        var (results, _, _) = EditPlanner.Build([scene], pauseMs: 250);
        Assert.Equal(60, Assert.Single(results).Frames);
    }

    [Fact]
    public void Hai_clip_de_trong_do_dai_bi_tu_choi()
    {
        Assert.False(EditPlanner.ValidClipOrder([null, null]));
        Assert.False(EditPlanner.ValidClipOrder([null, 1000])); // để trống không đứng cuối
        Assert.True(EditPlanner.ValidClipOrder([1000, null]));
        Assert.True(EditPlanner.ValidClipOrder([1000, 2000]));
    }

    [Fact]
    public void Canh_co_loi_ma_chua_co_giong_thi_chan_xuat()
    {
        var scene = new PlanScene(Guid.NewGuid(), "Có lời", null, null, false, [ReadyClip]);
        var (_, _, canRender) = EditPlanner.Build([scene], pauseMs: 250);
        Assert.False(canRender);
    }

    [Fact]
    public void Canh_chua_co_clip_thi_chan_xuat()
    {
        var scene = new PlanScene(Guid.NewGuid(), "", null, null, false, []);
        var (_, _, canRender) = EditPlanner.Build([scene], pauseMs: 250);
        Assert.False(canRender);
    }

    [Fact]
    public void Diem_bat_dau_sau_cuoi_clip_thi_chan_xuat()
    {
        var pastEnd = ReadyClip with { InMs = 6000 };
        var scene = new PlanScene(Guid.NewGuid(), "Có lời", 2000, MediaStatus.Ready, false, [pastEnd]);
        var (results, _, canRender) = EditPlanner.Build([scene], pauseMs: 250);
        Assert.False(canRender);
        Assert.Contains(results[0].Problems, p => p.Contains("sau cuối clip"));
    }

    [Fact]
    public void Clip_ngan_hon_canh_chi_canh_bao_khong_chan()
    {
        var shortClip = ReadyClip with { DurationMs = null, AssetDurationMs = 500 };
        var scene = new PlanScene(Guid.NewGuid(), "Có lời", 2000, MediaStatus.Ready, false, [shortClip]);
        var (results, _, canRender) = EditPlanner.Build([scene], pauseMs: 250);
        Assert.True(canRender);
        Assert.Contains(results[0].Problems, p => p.Contains("ngắn hơn cảnh"));
    }

    [Fact]
    public void ClipFrames_mot_clip_lay_het_khung_cua_canh()
    {
        Assert.Equal([68], EditPlanner.ClipFrames(68, [null]));
    }

    [Fact]
    public void ClipFrames_clip_cuoi_hap_thu_phan_du()
    {
        // Cảnh 90 khung (3.000 ms), clip đầu khai 1.000 ms (30 khung), clip cuối để trống lấp 60 khung còn lại.
        Assert.Equal([30, 60], EditPlanner.ClipFrames(90, [1000, null]));
    }

    [Fact]
    public void ClipFrames_cong_lai_dung_bang_so_khung_cua_canh()
    {
        var frames = EditPlanner.ClipFrames(60, [1000, 1000]);
        Assert.Equal(60, frames.Sum());
    }
}
