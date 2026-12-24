using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

namespace Bannerlord.VoiceOrders.Tests;

internal sealed class Stub : RealProxy
{
    private readonly Dictionary<string, Func<object?[], object?>> _answers;

    private Stub(Type type, Dictionary<string, Func<object?[], object?>> answers)
        : base(type) => _answers = answers;

    public static object Of(Type type, Dictionary<string, Func<object?[], object?>> answers) => new Stub(type, answers).GetTransparentProxy();

    public override IMessage Invoke(IMessage message)
    {
        var call = (IMethodCallMessage)message;
        var arguments = call.Args;
        return _answers.TryGetValue(call.MethodName, out var answer)
            ? new ReturnMessage(answer(arguments), arguments, arguments.Length, call.LogicalCallContext, call)
            : new ReturnMessage(new NotSupportedException($"{((MethodInfo)call.MethodBase).DeclaringType}.{call.MethodName} is not stubbed."), call);
    }
}
