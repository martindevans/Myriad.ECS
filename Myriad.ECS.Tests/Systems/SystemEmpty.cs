using Myriad.ECS.Systems;

namespace Myriad.ECS.Tests.Systems;

public class SystemEmpty<T>
    : ISystem<T>
{
    public void Update(T data)
    {
    }
}