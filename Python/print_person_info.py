import sys


def main():
    args = sys.argv[1:]
    if len(args) != 3:
        print("Usage: print_person_info.py <name> <age> <ethnicity>", file=sys.stderr)
        return 1

    print(
        f"My name is {args[0]}. "
        f"I was once {args[1]} years-old. "
        f"My ethnicity is {args[2]}."
    )
    return 0


if __name__ == "__main__":
    sys.exit(main())
