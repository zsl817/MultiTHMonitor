using CommunityToolkit.Mvvm.ComponentModel;

namespace MultiTHMonitor.ViewModel.Base;

/// <summary>
/// ViewModel 基类：基于 CommunityToolkit.Mvvm，提供属性变更通知能力。
/// 所有界面绑定视图模型继承此类。
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
}
