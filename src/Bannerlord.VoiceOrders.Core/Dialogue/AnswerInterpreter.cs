using System.Threading;
using System.Threading.Tasks;
using Bannerlord.VoiceOrders.Core.Audio;
using Bannerlord.VoiceOrders.Core.Speech;

namespace Bannerlord.VoiceOrders.Core.Dialogue;

public delegate Task<Interpretation<AnswerChoice>?> AnswerInterpreter(Utterance utterance, AnswerQuestion question, CancellationToken cancellation);
