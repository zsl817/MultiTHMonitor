using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.ViewModel.Dialogs;
using MultiTHMonitor.ViewModel.Notifications;

namespace MultiTHMonitor.ViewModel.ViewModels
{
    /// <summary>
    /// 分组配置弹窗的视图模型：对当前设备下的通信组进行新增 / 编辑 / 删除。
    /// 作为公用弹窗宿主的内容，通过基类获得关闭弹窗能力。
    /// </summary>
    public partial class GroupConfigViewModel : DialogViewModelBase
    {
        private readonly IGroupService _groupService;
        private readonly IToastService _toast;

        /// <summary>所属设备 ID（打开弹窗时由调用方传入，作为分组外键）。</summary>
        public long DeviceId { get; }

        /// <summary>所属设备名称（打开弹窗时由调用方传入）。</summary>
        public string DeviceName { get; }

        /// <summary>当前设备下的通信组列表。</summary>
        public ObservableCollection<GroupEntity> Groups { get; } = new();

        /// <summary>存储区可选项（也允许手动填写其它值）。</summary>
        public IReadOnlyList<string> StoreAreaOptions { get; } = new[]
        {
            "保持寄存器(4x)",
            "输入寄存器(3x)",
            "输入线圈(0x)",
            "离散输入(1x)"
        };

        // ===== 表单字段 =====

        [ObservableProperty]
        private string _groupName = string.Empty;

        [ObservableProperty]
        private string _storeArea = "保持寄存器(4x)";

        [ObservableProperty]
        private string _start = string.Empty;

        [ObservableProperty]
        private string _length = string.Empty;

        [ObservableProperty]
        private string _remark = string.Empty;

        /// <summary>列表中当前选中的通信组。</summary>
        [ObservableProperty]
        private GroupEntity? _selectedGroup;

        /// <summary>
        /// 构造函数：除容器注入的服务外，额外接收调用方传入的运行时参数。
        /// <para>工厂通过 ActivatorUtilities 按<b>类型</b>匹配构造函数参数：
        /// <c>Create&lt;GroupConfigViewModel&gt;(deviceEntity.Id, deviceEntity.Name)</c> 中的
        /// <c>long</c> → <paramref name="deviceId"/>，<c>string</c> → <paramref name="deviceName"/>。</para>
        /// </summary>
        public GroupConfigViewModel(
            IGroupService groupService,
            IToastService toastService,
            long deviceId,
            string deviceName)
        {
            _groupService = groupService;
            _toast = toastService;
            DeviceId = deviceId;
            DeviceName = deviceName;

            // 打开弹窗即加载当前设备下的通信组
            _ = LoadGroupsAsync();
        }

        /// <summary>选中列表记录时，把该记录的内容回填到表单，便于编辑。</summary>
        partial void OnSelectedGroupChanged(GroupEntity? value)
        {
            if (value is null)
            {
                return;
            }

            GroupName = value.GroupName;
            StoreArea = value.StoreArea;
            Start = value.Start.ToString();
            Length = value.Length.ToString();
            Remark = value.Remark;
        }

        // ===== 命令 =====

        /// <summary>新增通信组。</summary>
        [RelayCommand]
        private async Task AddAsync()
        {
            if (!TryBuildEntity(0, out var entity))
            {
                return;
            }

            try
            {
                await _groupService.CreateAsync(entity);
                _toast.Success("新增成功");
                ClearForm();
                await LoadGroupsAsync();
            }
            catch (Exception ex)
            {
                _toast.Error($"新增失败：{ex.Message}");
            }
        }

        /// <summary>编辑选中的通信组。</summary>
        [RelayCommand]
        private async Task EditAsync()
        {
            if (SelectedGroup is null)
            {
                _toast.Warning("请先选择要编辑的记录");
                return;
            }

            if (!TryBuildEntity(SelectedGroup.Id, out var entity))
            {
                return;
            }

            try
            {
                await _groupService.UpdateAsync(entity);
                _toast.Success("修改成功");
                ClearForm();
                await LoadGroupsAsync();
            }
            catch (Exception ex)
            {
                _toast.Error($"修改失败：{ex.Message}");
            }
        }

        /// <summary>删除选中的通信组。</summary>
        [RelayCommand]
        private async Task DeleteAsync()
        {
            if (SelectedGroup is null)
            {
                _toast.Warning("请先选择要删除的记录");
                return;
            }

            try
            {
                await _groupService.DeleteAsync(SelectedGroup.Id);
                _toast.Success("删除成功");
                ClearForm();
                await LoadGroupsAsync();
            }
            catch (Exception ex)
            {
                _toast.Error($"删除失败：{ex.Message}");
            }
        }

        // ===== 内部方法 =====

        /// <summary>加载当前设备下的通信组列表。</summary>
        private async Task LoadGroupsAsync()
        {
            try
            {
                var list = await _groupService.GetByDeviceIdAsync(DeviceId);

                SelectedGroup = null;
                Groups.Clear();
                foreach (var group in list)
                {
                    Groups.Add(group);
                }
            }
            catch (Exception ex)
            {
                _toast.Error($"加载分组失败：{ex.Message}");
            }
        }

        /// <summary>校验表单并构造分组实体；校验失败时提示并返回 false。</summary>
        private bool TryBuildEntity(long id, out GroupEntity entity)
        {
            entity = null!;

            if (string.IsNullOrWhiteSpace(GroupName))
            {
                _toast.Warning("请输入组名");
                return false;
            }

            if (string.IsNullOrWhiteSpace(StoreArea))
            {
                _toast.Warning("请选择或输入存储区");
                return false;
            }

            if (!ushort.TryParse(Start, out var start))
            {
                _toast.Warning("起始地址必须为 0-65535 之间的整数");
                return false;
            }

            if (!ushort.TryParse(Length, out var length) || length == 0)
            {
                _toast.Warning("长度必须为 1-65535 之间的整数");
                return false;
            }

            entity = new GroupEntity
            {
                Id = id,
                GroupName = GroupName.Trim(),
                DeviceId = DeviceId,
                DeviceName = DeviceName,
                StoreArea = StoreArea.Trim(),
                Start = start,
                Length = length,
                Remark = Remark.Trim()
            };
            return true;
        }

        /// <summary>清空表单输入。</summary>
        private void ClearForm()
        {
            GroupName = string.Empty;
            StoreArea = "保持寄存器(4x)";
            Start = string.Empty;
            Length = string.Empty;
            Remark = string.Empty;
        }
    }
}
