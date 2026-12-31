using MultiTHMonitor.BLL.Interfaces;
using MultiTHMonitor.Core.Entities;
using MultiTHMonitor.DAL.Repositories;

namespace MultiTHMonitor.BLL.Services
{
    /// <summary>
    /// 变量服务实现：负责变量的增删改查与基本校验。
    /// </summary>
    public class VariableService : IVariableService
    {
        private readonly IRepository<VariableEntity> _variableRepository;

        public VariableService(IRepository<VariableEntity> variableRepository)
        {
            _variableRepository = variableRepository;
        }

        // ===== 变量 CRUD =====

        /// <summary>
        /// 根据ID获取变量。
        /// </summary>
        public async Task<VariableEntity?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        {
            return await _variableRepository.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// 获取所有变量。
        /// </summary>
        public Task<IReadOnlyList<VariableEntity>> GetAllAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<VariableEntity>>(
                _variableRepository.Find(orderBy: q => q.OrderBy(x => x.Id)).ToList());
        }

        /// <summary>
        /// 根据通信组ID获取该组下的所有变量。
        /// </summary>
        public Task<IReadOnlyList<VariableEntity>> GetByGroupIdAsync(
            long groupId,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<IReadOnlyList<VariableEntity>>(
                _variableRepository.Find(
                    predicate: v => v.GroupId == groupId,
                    orderBy: q => q.OrderBy(x => x.Id)).ToList());
        }

        /// <summary>
        /// 根据变量名获取变量。
        /// </summary>
        public Task<VariableEntity?> GetByVariableNameAsync(
            string variableName,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(_variableRepository.Find(v => v.VariableName == variableName).FirstOrDefault());
        }

        /// <summary>
        /// 创建变量。
        /// </summary>
        public async Task<VariableEntity> CreateAsync(VariableEntity variable, CancellationToken cancellationToken = default)
        {
            // 同一通信组下的变量名不可重复
            if (_variableRepository.Any(v => v.GroupId == variable.GroupId && v.VariableName == variable.VariableName))
            {
                throw new InvalidOperationException(
                    $"通信组（Id={variable.GroupId}）下已存在同名变量 '{variable.VariableName}'。");
            }

            await _variableRepository.AddAsync(variable, cancellationToken).ConfigureAwait(false);
            await _variableRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return variable;
        }

        /// <summary>
        /// 更新变量。
        /// </summary>
        public async Task UpdateAsync(VariableEntity variable, CancellationToken cancellationToken = default)
        {
            var existing = await _variableRepository
                .GetByIdAsync(variable.Id, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException($"变量（Id={variable.Id}）不存在。");

            // 变量名或所属分组变更时校验唯一性
            if ((existing.GroupId != variable.GroupId || existing.VariableName != variable.VariableName)
                && _variableRepository.Any(v => v.Id != variable.Id
                                                && v.GroupId == variable.GroupId
                                                && v.VariableName == variable.VariableName))
            {
                throw new InvalidOperationException(
                    $"通信组（Id={variable.GroupId}）下已存在同名变量 '{variable.VariableName}'。");
            }

            // 更新变量基本信息
            existing.VariableName = variable.VariableName;
            existing.Start = variable.Start;
            existing.DataType = variable.DataType;
            existing.OffsetOrLength = variable.OffsetOrLength;
            existing.GroupName = variable.GroupName;
            existing.GroupId = variable.GroupId;
            existing.Remark = variable.Remark;
            existing.PosAlarm = variable.PosAlarm;
            existing.NegAlarm = variable.NegAlarm;
            existing.Scale = variable.Scale;
            existing.Offset = variable.Offset;

            _variableRepository.Update(existing);

            await _variableRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// 删除变量。
        /// </summary>
        public async Task DeleteAsync(long id, CancellationToken cancellationToken = default)
        {
            var existing = await _variableRepository
                .GetByIdAsync(id, cancellationToken)
                .ConfigureAwait(false);

            if (existing is null)
            {
                throw new InvalidOperationException($"变量（Id={id}）不存在。");
            }

            _variableRepository.Remove(existing);

            await _variableRepository.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
