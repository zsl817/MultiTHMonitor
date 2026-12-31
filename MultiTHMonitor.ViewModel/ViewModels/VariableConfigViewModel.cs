using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.ViewModel.Dialogs;
using MultiTHMonitor.ViewModel.Notifications;

namespace MultiTHMonitor.ViewModel.ViewModels
{
    /// <summary>
    /// 变量配置弹窗的视图模型：对当前设备下各通信组的变量进行新增 / 编辑 / 删除。
    /// 作为公用弹窗宿主的内容，通过基类获得关闭弹窗能力。
    /// </summary>
    public partial class VariableConfigViewModel : DialogViewModelBase
    {
        private readonly IVariableService _variableService;
        private readonly IGroupService _groupService;
        private readonly IToastService _toast;

        /// <summary>所属设备 ID（打开弹窗时由调用方传入）。</summary>
        public long DeviceId { get; }

        /// <summary>所属设备名称（打开弹窗时由调用方传入）。</summary>
        public string DeviceName { get; }

        /// <summary>当前设备下的通信组（下拉选择变量所属分组）。</summary>
        public ObservableCollection<GroupEntity> Groups { get; } = new();

        /// <summary>当前设备下所有分组下的变量列表。</summary>
        public ObservableCollection<VariableEntity> Variables { get; } = new();

        /// <summary>数据类型可选项。</summary>
        public IReadOnlyList<string> DataTypeOptions { get; } = new[]
        {
            "Bool",
            "Short",
            "UShort",
            "Int16",
            "UInt16",
            "Int32",
            "UInt32",
            "Float"
        };

        // ===== 表单字段 =====

        [ObservableProperty]
        private string _variableName = string.Empty;

        /// <summary>表单中所属通信组（下拉选中项）。</summary>
        [ObservableProperty]
        private GroupEntity? _selectedGroup;

        [ObservableProperty]
        private string _start = string.Empty;

        [ObservableProperty]
        private string _dataType = "UInt16";

        [ObservableProperty]
        private string _offsetOrLength = string.Empty;

        [ObservableProperty]
        private string _scale = "1";

        [ObservableProperty]
        private string _offset = "0";

        [ObservableProperty]
        private string _remark = string.Empty;

        [ObservableProperty]
        private bool _posAlarm;

        [ObservableProperty]
        private bool _negAlarm;

        /// <summary>列表中当前选中的变量。</summary>
        [ObservableProperty]
        private VariableEntity? _selectedVariable;

        /// <summary>
        /// 构造函数：除容器注入的服务外，额外接收调用方传入的运行时参数。
        /// <para>工厂通过 ActivatorUtilities 按<b>类型</b>匹配构造函数参数：
        /// <c>Create&lt;VariableConfigViewModel&gt;(deviceEntity.Id, deviceEntity.Name)</c> 中的
        /// <c>long</c> → <paramref name="deviceId"/>，<c>string</c> → <paramref name="deviceName"/>。</para>
        /// </summary>
        public VariableConfigViewModel(
            IVariableService variableService,
            IGroupService groupService,
            IToastService toastService,
            long deviceId,
            string deviceName)
        {
            _variableService = variableService;
            _groupService = groupService;
            _toast = toastService;
            DeviceId = deviceId;
            DeviceName = deviceName;

            // 打开弹窗即加载当前设备下的通信组与变量
            _ = LoadAsync();
        }

        /// <summary>选中列表记录时，把该记录的内容回填到表单，便于编辑。</summary>
        partial void OnSelectedVariableChanged(VariableEntity? value)
        {
            if (value is null)
            {
                return;
            }

            VariableName = value.VariableName;
            SelectedGroup = Groups.FirstOrDefault(g => g.Id == value.GroupId);
            Start = value.Start.ToString();
            DataType = value.DataType;
            OffsetOrLength = value.OffsetOrLength.ToString();
            Scale = value.Scale.ToString(CultureInfo.InvariantCulture);
            Offset = value.Offset.ToString(CultureInfo.InvariantCulture);
            Remark = value.Remark;
            PosAlarm = value.PosAlarm;
            NegAlarm = value.NegAlarm;
        }

        // ===== 命令 =====

        /// <summary>新增变量。</summary>
        [RelayCommand]
        private async Task AddAsync()
        {
            if (!TryBuildEntity(0, out var entity))
            {
                return;
            }

            try
            {
                await _variableService.CreateAsync(entity);
                _toast.Success("新增成功");
                ClearForm();
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _toast.Error($"新增失败：{ex.Message}");
            }
        }

        /// <summary>编辑选中的变量。</summary>
        [RelayCommand]
        private async Task EditAsync()
        {
            if (SelectedVariable is null)
            {
                _toast.Warning("请先选择要编辑的记录");
                return;
            }

            if (!TryBuildEntity(SelectedVariable.Id, out var entity))
            {
                return;
            }

            try
            {
                await _variableService.UpdateAsync(entity);
                _toast.Success("修改成功");
                ClearForm();
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _toast.Error($"修改失败：{ex.Message}");
            }
        }

        /// <summary>删除选中的变量。</summary>
        [RelayCommand]
        private async Task DeleteAsync()
        {
            if (SelectedVariable is null)
            {
                _toast.Warning("请先选择要删除的记录");
                return;
            }

            try
            {
                await _variableService.DeleteAsync(SelectedVariable.Id);
                _toast.Success("删除成功");
                ClearForm();
                await LoadAsync();
            }
            catch (Exception ex)
            {
                _toast.Error($"删除失败：{ex.Message}");
            }
        }

        // ===== 内部方法 =====

        /// <summary>加载当前设备下的通信组，以及这些分组下的所有变量。</summary>
        private async Task LoadAsync()
        {
            try
            {
                var groups = await _groupService.GetByDeviceIdAsync(DeviceId);

                SelectedVariable = null;
                Groups.Clear();
                foreach (var group in groups)
                {
                    Groups.Add(group);
                }

                Variables.Clear();
                foreach (var group in groups)
                {
                    var variables = await _variableService.GetByGroupIdAsync(group.Id);
                    foreach (var variable in variables)
                    {
                        Variables.Add(variable);
                    }
                }

                // 默认选中第一个通信组（用户已选且仍存在的分组保持不变）
                if (SelectedGroup is null || !Groups.Any(g => g.Id == SelectedGroup.Id))
                {
                    SelectedGroup = Groups.FirstOrDefault();
                }
            }
            catch (Exception ex)
            {
                _toast.Error($"加载变量失败：{ex.Message}");
            }
        }

        /// <summary>校验表单并构造变量实体；校验失败时提示并返回 false。</summary>
        private bool TryBuildEntity(long id, out VariableEntity entity)
        {
            entity = null!;

            if (string.IsNullOrWhiteSpace(VariableName))
            {
                _toast.Warning("请输入变量名");
                return false;
            }

            if (SelectedGroup is null)
            {
                _toast.Warning("请选择所属通信组");
                return false;
            }

            if (string.IsNullOrWhiteSpace(DataType))
            {
                _toast.Warning("请选择数据类型");
                return false;
            }

            if (!ushort.TryParse(Start, out var start))
            {
                _toast.Warning("起始索引必须为 0-65535 之间的整数");
                return false;
            }

            if (!int.TryParse(OffsetOrLength, out var offsetOrLength) || offsetOrLength < 0)
            {
                _toast.Warning("位偏移/长度必须为不小于 0 的整数");
                return false;
            }

            if (!float.TryParse(Scale, NumberStyles.Float, CultureInfo.InvariantCulture, out var scale))
            {
                _toast.Warning("线性系数必须为数字");
                return false;
            }

            if (!float.TryParse(Offset, NumberStyles.Float, CultureInfo.InvariantCulture, out var offset))
            {
                _toast.Warning("偏移值必须为数字");
                return false;
            }

            entity = new VariableEntity
            {
                Id = id,
                VariableName = VariableName.Trim(),
                GroupId = SelectedGroup.Id,
                GroupName = SelectedGroup.GroupName,
                Start = start,
                DataType = DataType,
                OffsetOrLength = offsetOrLength,
                Scale = scale,
                Offset = offset,
                PosAlarm = PosAlarm,
                NegAlarm = NegAlarm,
                Remark = Remark.Trim()
            };
            return true;
        }

        /// <summary>清空表单输入（保留所属通信组与数据类型，便于连续录入同组变量）。</summary>
        private void ClearForm()
        {
            VariableName = string.Empty;
            Start = string.Empty;
            OffsetOrLength = string.Empty;
            Scale = "1";
            Offset = "0";
            Remark = string.Empty;
            PosAlarm = false;
            NegAlarm = false;
        }
    }
}
