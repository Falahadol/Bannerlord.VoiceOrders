using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public delegate Task<Interpretation<TalkDecision>> TalkInterpreter(TalkQuestion question, CancellationToken cancellation);
