// The FinderOuter
// Copyright (c) 2020 Coding Enthusiast
// Distributed under the MIT software license, see the accompanying
// file LICENCE or http://www.opensource.org/licenses/mit-license.php.

using FinderOuter.Backend;
using FinderOuter.Models;
using FinderOuter.Services;
using FinderOuter.Services.SearchSpaces;
using ReactiveUI;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;

namespace FinderOuter.ViewModels
{
    public class EthKeystoreViewModel : OptionVmBase
    {
        // Makes designer happy!
        public EthKeystoreViewModel() : this(new Settings())
        {
        }

        public EthKeystoreViewModel(Settings settings)
        {
            Result.Settings = settings;
            Service = new(Result);

            PassRecoveryModeList = ListHelper.GetEnumDescItems<PassRecoveryMode>().ToArray();
            SelectedPassRecoveryMode = PassRecoveryModeList.First();

            this.WhenAnyValue(x => x.SelectedPassRecoveryMode.Value)
                .Subscribe(x =>
                {
                    IsWordListMode = x == PassRecoveryMode.WordList;
                    IsCheckBoxVisible = x == PassRecoveryMode.Alphanumeric;
                });

            IObservable<bool> isFindEnabled = this.WhenAnyValue(
                x => x.Input,
                x => x.Result.CurrentState,
                (inp, state) =>
                            !string.IsNullOrEmpty(inp) &&
                            state != State.Working);

            FindCommand = ReactiveCommand.Create(Find, isFindEnabled);

            IObservable<bool> isExampleEnable = this.WhenAnyValue(x => x.Result.CurrentState, (state) => state != State.Working);
            ExampleCommand = ReactiveCommand.Create(Example, isExampleEnable);

            SetExamples(GetExampleData());

            IObservable<bool> canAdd = this.WhenAnyValue(x => x.IsProcessed, (b) => b == true);

            StartCommand = ReactiveCommand.Create(Start, isFindEnabled);
            AddCommand = ReactiveCommand.Create(Add, canAdd);
            AddAllCommand = ReactiveCommand.Create(AddAll, canAdd);
            AddLowerCommand = ReactiveCommand.Create(AddLower, canAdd);
            AddUpperCommand = ReactiveCommand.Create(AddUpper, canAdd);
            AddNumberCommand = ReactiveCommand.Create(AddNumber, canAdd);
            AddSymbolCommand = ReactiveCommand.Create(AddSymbol, canAdd);

            CopyCommand = ReactiveCommand.Create(Copy, isFindEnabled);
        }


        public override string OptionName => "Ethereum keystore pass";
        public override string Description =>
            $"This option recovers the password for an Ethereum keystore (UTC) file." +
            $"{Environment.NewLine}" +
            $"Paste the full keystore JSON content into the input field. " +
            $"Only PBKDF2-SHA256 key derivation is supported." +
            $"{Environment.NewLine}" +
            $"Select a recovery mode: Word list (provide possible words/chars per position), " +
            $"Alphanumeric (brute-force with character sets), or Custom characters (define your own char set).";

        public static string PassLenToolTip => "Number of words or segments the password is split into.";
        public static string AllSymbols => $"Symbols ({ConstantsFO.AllSymbols})";

        private readonly EthKeystoreSearchSpace searchSpace = new();

        public EthKeystoreService Service { get; }
        public IPasswordService PassService { get; set; } = new PasswordService();

        public IEnumerable<DescriptiveItem<PassRecoveryMode>> PassRecoveryModeList { get; }

        private DescriptiveItem<PassRecoveryMode> _recMode;
        public DescriptiveItem<PassRecoveryMode> SelectedPassRecoveryMode
        {
            get => _recMode;
            set => this.RaiseAndSetIfChanged(ref _recMode, value);
        }

        private bool _isWordListMode = true;
        public bool IsWordListMode
        {
            get => _isWordListMode;
            set => this.RaiseAndSetIfChanged(ref _isWordListMode, value);
        }

        private bool _isChkVisible;
        public bool IsCheckBoxVisible
        {
            get => _isChkVisible;
            set => this.RaiseAndSetIfChanged(ref _isChkVisible, value);
        }

        private bool _isUpper;
        public bool IsUpperCase
        {
            get => _isUpper;
            set => this.RaiseAndSetIfChanged(ref _isUpper, value);
        }

        private bool _isLower;
        public bool IsLowerCase
        {
            get => _isLower;
            set => this.RaiseAndSetIfChanged(ref _isLower, value);
        }

        private bool _isNum;
        public bool IsNumber
        {
            get => _isNum;
            set => this.RaiseAndSetIfChanged(ref _isNum, value);
        }

        private bool _isSym;
        public bool IsSymbol
        {
            get => _isSym;
            set => this.RaiseAndSetIfChanged(ref _isSym, value);
        }

        private bool _useSpace;
        public bool UseSpace
        {
            get => _useSpace;
            set => this.RaiseAndSetIfChanged(ref _useSpace, value);
        }

        private string _customChars;
        public string CustomChars
        {
            get => _customChars;
            set => this.RaiseAndSetIfChanged(ref _customChars, value);
        }

        public PasswordType PassType
        {
            get
            {
                PasswordType result = PasswordType.None;
                if (IsUpperCase) result |= PasswordType.UpperCase;
                if (IsLowerCase) result |= PasswordType.LowerCase;
                if (IsNumber) result |= PasswordType.Numbers;
                if (IsSymbol) result |= PasswordType.Symbols;
                if (UseSpace) result |= PasswordType.Space;
                return result;
            }
        }

        private int _passLen = 1;
        public int PassLength
        {
            get => _passLen;
            set
            {
                if (value < 1)
                    value = 1;

                if (value != _passLen)
                {
                    this.RaiseAndSetIfChanged(ref _passLen, value);
                    isChanged = true;
                }
            }
        }


        private void Start()
        {
            InitSearchSpace();
            IsProcessed = searchSpace.Process(Input, PassLength, out string error);
            FinishSearchSpace(searchSpace.PasswordLength, error);
        }

        private void AddToList(IEnumerable<string> items)
        {
            foreach (string item in items)
            {
                if (!CurrentItems.Contains(item))
                    CurrentItems.Add(item);
            }
        }

        public IReactiveCommand AddAllCommand { get; }
        private void AddAll()
        {
            if (searchSpace.AllWords is not null && searchSpace.AllWords.Length != 0)
                AddToList(searchSpace.AllWords);
            else
                Result.AddMessage("No password list is defined. Type or paste possible passwords into the text box and click '+'.");
        }

        public IReactiveCommand AddCommand { get; }
        private void Add()
        {
            if (!string.IsNullOrEmpty(ToAdd))
            {
                if (!CurrentItems.Contains(ToAdd))
                {
                    CurrentItems.Add(ToAdd);
                    ToAdd = string.Empty;
                }
                else
                {
                    Result.AddMessage($"\"{ToAdd}\" is already in the list.");
                }
            }
        }

        public IReactiveCommand AddLowerCommand { get; }
        private void AddLower() => AddToList(ConstantsFO.LowerCase.ToCharArray().Select(c => c.ToString()));

        public IReactiveCommand AddUpperCommand { get; }
        private void AddUpper() => AddToList(ConstantsFO.UpperCase.ToCharArray().Select(c => c.ToString()));

        public IReactiveCommand AddNumberCommand { get; }
        private void AddNumber() => AddToList(ConstantsFO.Numbers.ToCharArray().Select(c => c.ToString()));

        public IReactiveCommand AddSymbolCommand { get; }
        private void AddSymbol() => AddToList(ConstantsFO.AllSymbols.ToCharArray().Select(c => c.ToString()));


        public override async void Find()
        {
            if (IsWordListMode)
            {
                if (isChanged && IsProcessed)
                {
                    MessageBoxResult res = await WinMan.ShowMessageBox(MessageBoxType.YesNo, ConstantsFO.ChangedMessage);
                    if (res == MessageBoxResult.Yes)
                        IsProcessed = false;
                    else
                    {
                        ResetSearchSpace();
                        return;
                    }
                }

                if (!IsProcessed)
                {
                    Start();
                }

                if (IsProcessed)
                {
                    if (allItems.Length > 0 && allItems.Any(x => x.Count == 0))
                    {
                        Result.AddMessage("Add at least one possible password to each position, then click Find again.");
                        return;
                    }

                    if (searchSpace.SetValues(allItems.Select(x => x.ToArray()).ToArray(), out string error))
                    {
                        Service.Find(searchSpace);
                        ResetSearchSpace();
                    }
                    else
                    {
                        Result.AddMessage(error);
                    }
                }
            }
            else
            {
                byte[] allValues;
                string error;
                bool success;

                if (SelectedPassRecoveryMode.Value == PassRecoveryMode.Alphanumeric)
                    success = PassService.TryGetAllValues(PassType, out allValues, out error);
                else
                    success = PassService.TryGetAllValues(CustomChars, out allValues, out error);

                if (!success)
                {
                    Result.Init();
                    Result.Fail(error);
                    return;
                }

                if (!searchSpace.Process(Input, PassLength, out error))
                {
                    Result.Init();
                    Result.Fail(error);
                    return;
                }

                if (searchSpace.SetAlphanumericValues(allValues, out error))
                    Service.FindAlphanumeric(searchSpace);
                else
                {
                    Result.Init();
                    Result.Fail(error);
                }
            }
        }


        public void Example()
        {
            object[] ex = GetNextExample();

            Input = (string)ex[0];
            PassLength = (int)ex[1];

            Start();

            Debug.Assert(allItems.Length == PassLength);
            string[][] items = (string[][])ex[2];
            for (int i = 0; i < items.Length; i++)
            {
                foreach (var item in items[i])
                    allItems[i].Add(item);
            }

            Result.Message = $"Example {exampleIndex} of {totalExampleCount}. Source: {(string)ex[3]}";
        }

        private ExampleData GetExampleData()
        {
            return new ExampleData<string, int, string[][], string>()
            {
                {
                    // This is a standard Ethereum keystore (version 3) with password "testpassword".
                    // Salt, iterations=1024, and MAC are from the Ethereum wiki test vector.
                    "{\"crypto\":{\"cipher\":\"aes-128-ctr\",\"cipherparams\":{\"iv\":\"6087dab2f9fdbbfaddc31a909735c1e6\"},\"ciphertext\":\"5318b4d5bcd28de64ee5559e671353e16f075ecae9f99c7a79a38af5f869aa46\",\"kdf\":\"pbkdf2\",\"kdfparams\":{\"c\":1024,\"dklen\":32,\"prf\":\"hmac-sha256\",\"salt\":\"ae3cd4e7013836a3df6bd7241b12db061dbe2c6785853cce422d76a28f244b61\"},\"mac\":\"517ead924a9d0dc3124507e3393d175ce3ff7c1e96529c6c555ce9e51205e9b2\"},\"id\":\"3198bc9c-6672-5ab3-d995-4942343ae5b6\",\"version\":3}",
                    1, // Pass length (password is a single word)
                    new string[1][]
                    {
                        new string[4] { "testpassword", "password", "test123", "ethereum" },
                    },
                    $"Ethereum wiki test vector (https://github.com/ethereum/wiki/wiki/Web3-Secret-Storage-Definition){Environment.NewLine}" +
                    $"Password is 'testpassword'. Word list contains 4 candidates.{Environment.NewLine}" +
                    $"Estimated time: a few seconds"
                },
            };
        }
    }
}
