using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Speech.Recognition;

namespace TIAgentAI
{
    /// <summary>Dictado continuo con el reconocedor de escritorio de Windows (System.Speech).</summary>
    internal sealed class VoiceInput : IDisposable
    {
        private SpeechRecognitionEngine _engine;
        private volatile bool _listening;
        private bool _disposed;

        public event Action<string> PhraseRecognized;
        public event Action Stopped;
        public event Action<string> Failed;

        public bool IsListening
        {
            get { return _listening; }
        }

        public static string PreferredCultureName(bool english)
        {
            RecognizerInfo info = SelectRecognizer(english);
            return info == null ? "" : info.Culture.Name;
        }

        public void Start(bool english)
        {
            if (_disposed) throw new ObjectDisposedException("VoiceInput");
            Stop();

            RecognizerInfo info = SelectRecognizer(english);
            if (info == null)
                throw new InvalidOperationException("Windows no tiene un reconocedor de voz instalado.");

            SpeechRecognitionEngine engine = null;
            try
            {
                engine = new SpeechRecognitionEngine(info);
                engine.LoadGrammar(new DictationGrammar());
                engine.SpeechRecognized += OnSpeechRecognized;
                engine.RecognizeCompleted += OnRecognizeCompleted;
                engine.SetInputToDefaultAudioDevice();
                _engine = engine;
                _listening = true;
                engine.RecognizeAsync(RecognizeMode.Multiple);
            }
            catch
            {
                _listening = false;
                if (_engine == engine) _engine = null;
                if (engine != null)
                {
                    try { engine.SpeechRecognized -= OnSpeechRecognized; } catch { }
                    try { engine.RecognizeCompleted -= OnRecognizeCompleted; } catch { }
                    try { engine.Dispose(); } catch { }
                }
                throw;
            }
        }

        public void Stop()
        {
            _listening = false;
            SpeechRecognitionEngine engine = _engine;
            _engine = null;
            if (engine == null) return;
            try { engine.SpeechRecognized -= OnSpeechRecognized; } catch { }
            try { engine.RecognizeCompleted -= OnRecognizeCompleted; } catch { }
            try { engine.RecognizeAsyncCancel(); } catch { }
            try { engine.Dispose(); } catch { }
        }

        private void OnSpeechRecognized(object sender, SpeechRecognizedEventArgs e)
        {
            if (!_listening || e.Result == null) return;
            string text = "";
            try { text = e.Result.Text; } catch { }
            if (string.IsNullOrEmpty(text)) return;
            Action<string> handler = PhraseRecognized;
            if (handler != null)
            {
                try { handler(text); } catch { }
            }
        }

        private void OnRecognizeCompleted(object sender, RecognizeCompletedEventArgs e)
        {
            if (!_listening) return;
            _listening = false;
            if (e.Error != null)
            {
                Action<string> failed = Failed;
                if (failed != null)
                {
                    try { failed(e.Error.Message); } catch { }
                }
                return;
            }
            Action stopped = Stopped;
            if (stopped != null)
            {
                try { stopped(); } catch { }
            }
        }

        private static RecognizerInfo SelectRecognizer(bool english)
        {
            ReadOnlyCollection<RecognizerInfo> list;
            try { list = SpeechRecognitionEngine.InstalledRecognizers(); }
            catch { return null; }
            if (list == null || list.Count == 0) return null;

            string exact = english ? "en-US" : "es-ES";
            string family = english ? "en" : "es";
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Culture.Name, exact, StringComparison.OrdinalIgnoreCase)) return list[i];
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].Culture.TwoLetterISOLanguageName, family, StringComparison.OrdinalIgnoreCase)) return list[i];
            }
            CultureInfo ui = CultureInfo.CurrentUICulture;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Culture.Name.Equals(ui.Name, StringComparison.OrdinalIgnoreCase)) return list[i];
            }
            return list[0];
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
        }
    }
}
